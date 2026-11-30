using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Inventory;
using RaizesDoNordeste.Application.Loyalty;
using RaizesDoNordeste.Application.Units;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Catalog;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Inventory;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Payments;
using RaizesDoNordeste.Domain.Units;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Orders;

public sealed class OrderService(
    IAppDbContext db,
    ICurrentUser currentUser,
    StockLedger stockLedger,
    LoyaltyLedger loyaltyLedger,
    CustomerSegments customerSegments,
    OrderCancellation cancellation,
    OrderMapper mapper,
    AuditTrail auditTrail,
    TimeProvider timeProvider)
{
    public async Task<OrderResult> CreateAsync(CreateOrderRequest request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var key = Errors.RequireIdempotencyKey(idempotencyKey);
        var userId = currentUser.RequireUserId();
        var role = currentUser.RequireRole();
        var channel = request.Channel!.Value;
        var items = request.Items!;
        var fingerprint = Fingerprint.Of(new
        {
            request.UnitId,
            Channel = channel.ToString(),
            Items = items.Select(item => new { item.ProductId, item.Quantity, Notes = item.Notes?.Trim() }),
            request.CampaignId,
            PointsToRedeem = request.PointsToRedeem ?? 0
        });

        var replay = await FindReplayAsync(userId, key, fingerprint, cancellationToken);
        if (replay is not null)
        {
            return replay;
        }

        if (!OrderPermissions.CanPlaceOrder(role, channel))
        {
            throw DomainException.BusinessRule(
                ErrorCodes.ChannelNotAllowed,
                $"Role {role.ToUpperSnakeCase()} cannot place orders on channel {channel.ToUpperSnakeCase()}.");
        }

        if (role.IsUnitBound() && currentUser.UnitId != request.UnitId)
        {
            throw DomainException.Forbidden(ErrorCodes.UnitScopeViolation, "You can only place orders for your own unit.");
        }

        var now = timeProvider.GetUtcNow();
        var unit = await LoadOrderableUnitAsync(request.UnitId, channel, now, cancellationToken);
        var lines = await PriceLinesAsync(unit, items, now, cancellationToken);
        var customer = role == UserRole.Customer
            ? await db.Users.AsNoTracking().FirstAsync(user => user.Id == userId, cancellationToken)
            : null;
        var promotion = await ResolvePromotionAsync(customer, unit, request.CampaignId, now, cancellationToken);
        var pointsToRedeem = request.PointsToRedeem ?? 0;
        await EnsurePointsRedeemableAsync(customer, pointsToRedeem, cancellationToken);

        var order = Order.Create(
            unit.Id,
            customer?.Id,
            userId,
            channel,
            lines,
            promotion,
            pointsToRedeem,
            LoyaltyPolicy.RedemptionValue(pointsToRedeem),
            key,
            fingerprint,
            now);

        try
        {
            await db.ExecuteInTransactionAsync(
                async token =>
                {
                    await ReserveStockAsync(order, userId, now, token);
                    if (customer is not null && pointsToRedeem > 0 &&
                        !await loyaltyLedger.TryDebitAsync(customer.Id, order.Id, LoyaltyTransactionType.Redeem, pointsToRedeem, now, token))
                    {
                        throw DomainException.BusinessRule(ErrorCodes.InsufficientPoints, "Insufficient loyalty points.");
                    }

                    db.Orders.Add(order);
                    await db.SaveChangesAsync(token);
                },
                cancellationToken);
        }
        catch (Exception exception) when (db.IsUniqueViolation(exception))
        {
            db.ClearChanges();
            var concurrentReplay = await FindReplayAsync(userId, key, fingerprint, cancellationToken);
            if (concurrentReplay is null)
            {
                throw;
            }

            return concurrentReplay;
        }

        return new OrderResult(mapper.ToResponse(order, []), false);
    }

    public async Task<OrderResponse> GetAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await db.Orders
            .AsNoTracking()
            .Include(candidate => candidate.Items)
            .Include(candidate => candidate.StatusHistory)
            .AsSplitQuery()
            .FindVisibleAsync(currentUser, orderId, cancellationToken);
        return await ToResponseAsync(order, cancellationToken);
    }

    public async Task<PagedResponse<OrderSummaryResponse>> ListAsync(OrderQuery query, CancellationToken cancellationToken)
    {
        var orders = db.Orders.AsNoTracking().VisibleTo(currentUser);
        if (query.UnitId.HasValue)
        {
            if (currentUser.RequireRole() is not (UserRole.Admin or UserRole.Customer))
            {
                currentUser.EnsureUnitAccess(query.UnitId.Value);
            }

            orders = orders.Where(order => order.UnitId == query.UnitId);
        }

        if (query.Status.HasValue)
        {
            orders = orders.Where(order => order.Status == query.Status);
        }

        if (query.Channel.HasValue)
        {
            orders = orders.Where(order => order.Channel == query.Channel);
        }

        if (query.From.HasValue)
        {
            orders = orders.Where(order => order.CreatedAt >= query.From);
        }

        if (query.To.HasValue)
        {
            orders = orders.Where(order => order.CreatedAt <= query.To);
        }

        var page = await orders
            .OrderByDescending(order => order.CreatedAt)
            .Select(order => new
            {
                order.Id,
                order.UnitId,
                order.CustomerId,
                order.Channel,
                order.Status,
                order.Total,
                ItemCount = order.Items.Sum(item => item.Quantity),
                order.CreatedAt,
                order.PaidAt
            })
            .ToPagedResponseAsync(query.Paging, cancellationToken);

        return new PagedResponse<OrderSummaryResponse>(
            page.Items
                .Select(order => new OrderSummaryResponse(
                    order.Id,
                    OrderAccess.ReferenceOf(order.Id),
                    order.UnitId,
                    order.CustomerId,
                    order.Channel,
                    order.Status,
                    order.Total,
                    order.ItemCount,
                    order.CreatedAt,
                    order.PaidAt))
                .ToList(),
            page.Page,
            page.PageSize,
            page.TotalCount);
    }

    public async Task<OrderResponse> ChangeStatusAsync(Guid orderId, ChangeOrderStatusRequest request, CancellationToken cancellationToken)
    {
        var role = currentUser.RequireRole();
        var target = request.Status!.Value;
        var order = await LoadTrackedAsync(orderId, cancellationToken);

        if (!OrderPermissions.CanSetStatus(role, target))
        {
            throw DomainException.Forbidden(
                ErrorCodes.StatusChangeNotAllowed,
                $"Role {role.ToUpperSnakeCase()} cannot set status {target.ToUpperSnakeCase()}.");
        }

        order.ChangeStatus(target, currentUser.RequireUserId(), request.PickupCode, timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(order, cancellationToken);
    }

    public async Task<OrderResponse> CancelAsync(Guid orderId, CancelOrderRequest request, CancellationToken cancellationToken)
    {
        var role = currentUser.RequireRole();
        var order = await LoadTrackedAsync(orderId, cancellationToken);
        order.EnsureCanTransition(OrderStatus.Cancelled);

        if (!OrderPermissions.CanCancel(role, order.Status))
        {
            throw DomainException.Forbidden(
                ErrorCodes.CancellationNotAllowed,
                $"Role {role.ToUpperSnakeCase()} cannot cancel an order in status {order.Status.ToUpperSnakeCase()}.");
        }

        await cancellation.CancelAsync(order, currentUser.RequireUserId(), request.Reason.Trim(), cancellationToken);
        return await ToResponseAsync(order, cancellationToken);
    }

    public async Task<OrderResponse> ApplyManualDiscountAsync(Guid orderId, ManualDiscountRequest request, CancellationToken cancellationToken)
    {
        var role = currentUser.RequireRole();
        if (!OrderPermissions.CanApplyManualDiscount(role))
        {
            throw DomainException.Forbidden(ErrorCodes.Forbidden, "Only managers and administrators can apply manual discounts.");
        }

        var order = await LoadTrackedAsync(orderId, cancellationToken);
        if (await db.Payments.AnyAsync(
                payment => payment.OrderId == orderId && (payment.Status == PaymentStatus.Pending || payment.Status == PaymentStatus.Failed),
                cancellationToken))
        {
            throw DomainException.Conflict(ErrorCodes.PaymentInProgress, "A payment is in progress for this order.");
        }

        var previousTotal = order.Total;
        order.ApplyManualDiscount(request.Amount!.Value, request.Reason.Trim(), timeProvider.GetUtcNow());
        auditTrail.Record(
            AuditAction.ManualDiscountApplied,
            nameof(Order),
            order.Id.ToString(),
            order.UnitId,
            order.ManualDiscountReason,
            new { amount = order.ManualDiscountAmount, previousTotal, newTotal = order.Total });
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(order, cancellationToken);
    }

    public async Task<IReadOnlyList<KitchenQueueItemResponse>> GetKitchenQueueAsync(Guid unitId, CancellationToken cancellationToken)
    {
        currentUser.EnsureUnitAccess(unitId);
        if (!await db.Units.AnyAsync(unit => unit.Id == unitId, cancellationToken))
        {
            throw UnitService.UnitNotFound();
        }

        var now = timeProvider.GetUtcNow();
        var orders = await db.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Where(order => order.UnitId == unitId && (order.Status == OrderStatus.Paid || order.Status == OrderStatus.InPreparation))
            .OrderBy(order => order.PaidAt)
            .ThenBy(order => order.CreatedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        return orders
            .Select(order => new KitchenQueueItemResponse(
                order.Id,
                OrderAccess.ReferenceOf(order.Id),
                order.Channel,
                order.Status,
                order.PaidAt,
                order.PaidAt.HasValue ? (int)Math.Max(0, (now - order.PaidAt.Value).TotalMinutes) : 0,
                order.Items.Select(item => new KitchenQueueLineResponse(item.ProductName, item.Quantity, item.Notes)).ToList()))
            .ToList();
    }

    private async Task<OrderResult?> FindReplayAsync(Guid userId, string key, string fingerprint, CancellationToken cancellationToken)
    {
        var existing = await db.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Include(order => order.StatusHistory)
            .AsSplitQuery()
            .FirstOrDefaultAsync(order => order.CreatedByUserId == userId && order.IdempotencyKey == key, cancellationToken);
        if (existing is null)
        {
            return null;
        }

        if (existing.IdempotencyFingerprint != fingerprint)
        {
            throw DomainException.Conflict(
                ErrorCodes.IdempotencyKeyReused,
                "This Idempotency-Key was already used with a different request.");
        }

        return new OrderResult(await ToResponseAsync(existing, cancellationToken), true);
    }

    private async Task<Unit> LoadOrderableUnitAsync(Guid unitId, OrderChannel channel, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var unit = await db.Units.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == unitId, cancellationToken)
            ?? throw UnitService.UnitNotFound();

        if (!unit.IsActive)
        {
            throw DomainException.BusinessRule(ErrorCodes.UnitInactive, "The unit is not active.");
        }

        if (!unit.AcceptsChannel(channel))
        {
            throw DomainException.BusinessRule(
                ErrorCodes.ChannelNotSupportedByUnit,
                $"The unit does not accept orders on channel {channel.ToUpperSnakeCase()}.",
                new Dictionary<string, object?> { ["acceptedChannels"] = unit.AcceptedChannels });
        }

        if (!unit.IsOpenAt(now))
        {
            throw DomainException.BusinessRule(
                ErrorCodes.UnitClosed,
                $"The unit is closed. Opening hours: {unit.OpeningTime:HH\\:mm}-{unit.ClosingTime:HH\\:mm} ({unit.TimeZoneId}).");
        }

        return unit;
    }

    private async Task<List<OrderLine>> PriceLinesAsync(
        Unit unit,
        IReadOnlyList<CreateOrderItemRequest> items,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var productIds = items.Select(item => item.ProductId).Distinct().ToList();
        var offerings = await db.UnitProducts
            .AsNoTracking()
            .Include(offering => offering.Product)
            .Where(offering => offering.UnitId == unit.Id && productIds.Contains(offering.ProductId))
            .ToDictionaryAsync(offering => offering.ProductId, cancellationToken);
        var localMonth = unit.ToLocalTime(now).Month;

        var lines = new List<OrderLine>(items.Count);
        foreach (var item in items)
        {
            if (!offerings.TryGetValue(item.ProductId, out var offering) || !offering.IsOnMenu(unit, offering.Product, localMonth))
            {
                throw DomainException.BusinessRule(
                    ErrorCodes.ProductUnavailable,
                    "A product of the order is not available in this unit's menu.",
                    new Dictionary<string, object?> { ["productId"] = item.ProductId });
            }

            lines.Add(new OrderLine(item.ProductId, offering.Product.Name, offering.EffectivePrice(offering.Product), item.Quantity, item.Notes));
        }

        return lines;
    }

    private async Task<PromotionDiscount> ResolvePromotionAsync(
        User? customer,
        Unit unit,
        Guid? campaignId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (customer is null)
        {
            if (campaignId.HasValue)
            {
                throw DomainException.BusinessRule(ErrorCodes.DiscountNotAllowed, "Campaigns are only available to identified customers.");
            }

            return PromotionDiscount.None;
        }

        var profile = await customerSegments.ProfileAsync(customer, now, cancellationToken);
        var tierDiscount = customer.HasLoyaltyConsent && LoyaltyPolicy.DiscountPercentFor(profile.Tier) > 0
            ? new PromotionDiscount(PromotionDiscountSource.LoyaltyTier, LoyaltyPolicy.DiscountPercentFor(profile.Tier), null)
            : PromotionDiscount.None;

        if (!campaignId.HasValue)
        {
            return tierDiscount;
        }

        if (!customer.HasMarketingConsent)
        {
            throw DomainException.BusinessRule(ErrorCodes.MarketingConsentRequired, "Campaigns require the marketing consent.");
        }

        var campaign = await db.Campaigns.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == campaignId, cancellationToken)
            ?? throw DomainException.NotFound(ErrorCodes.CampaignNotFound, "Campaign not found.");
        if (!campaign.IsEligible(profile, now) || !campaign.AppliesToRegion(unit.Region))
        {
            throw DomainException.BusinessRule(ErrorCodes.CampaignNotEligible, "The customer is not eligible for this campaign in this unit.");
        }

        return PromotionDiscount.Best(
            tierDiscount,
            new PromotionDiscount(PromotionDiscountSource.Campaign, campaign.DiscountPercent, campaign.Id));
    }

    private async Task EnsurePointsRedeemableAsync(User? customer, int pointsToRedeem, CancellationToken cancellationToken)
    {
        if (pointsToRedeem == 0)
        {
            return;
        }

        if (customer is null)
        {
            throw DomainException.BusinessRule(ErrorCodes.DiscountNotAllowed, "Points can only be redeemed by identified customers.");
        }

        if (!customer.HasLoyaltyConsent)
        {
            throw DomainException.BusinessRule(ErrorCodes.LoyaltyConsentRequired, "Redeeming points requires the loyalty program consent.");
        }

        LoyaltyPolicy.EnsureRedeemable(pointsToRedeem, await loyaltyLedger.BalanceAsync(customer.Id, cancellationToken));
    }

    private async Task ReserveStockAsync(Order order, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (var line in order.Items.GroupBy(item => item.ProductId).OrderBy(line => line.Key))
        {
            var quantity = line.Sum(item => item.Quantity);
            if (!await stockLedger.TryDecreaseAsync(order.UnitId, line.Key, quantity, now, cancellationToken))
            {
                throw DomainException.Conflict(
                    ErrorCodes.InsufficientStock,
                    $"Insufficient stock for product '{line.First().ProductName}'.",
                    new Dictionary<string, object?> { ["productId"] = line.Key, ["requested"] = quantity });
            }

            db.InventoryMovements.Add(new InventoryMovement(
                order.UnitId,
                line.Key,
                InventoryMovementType.OrderReservation,
                -quantity,
                null,
                order.Id,
                userId,
                now));
        }
    }

    private async Task<Order> LoadTrackedAsync(Guid orderId, CancellationToken cancellationToken) =>
        await db.Orders
            .Include(order => order.Items)
            .Include(order => order.StatusHistory)
            .AsSplitQuery()
            .FindVisibleAsync(currentUser, orderId, cancellationToken);

    private async Task<OrderResponse> ToResponseAsync(Order order, CancellationToken cancellationToken)
    {
        var payments = await db.Payments
            .AsNoTracking()
            .Where(payment => payment.OrderId == order.Id)
            .ToListAsync(cancellationToken);
        return mapper.ToResponse(order, payments);
    }
}

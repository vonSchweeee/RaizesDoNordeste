using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Menu;
using RaizesDoNordeste.Application.Units;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Inventory;

namespace RaizesDoNordeste.Application.Inventory;

public sealed class InventoryService(
    IAppDbContext db,
    ICurrentUser currentUser,
    StockLedger stockLedger,
    AuditTrail auditTrail,
    MenuCache menuCache,
    TimeProvider timeProvider)
{
    private const int MaximumAdjustmentAttempts = 5;

    public async Task<IReadOnlyList<InventoryItemResponse>> ListAsync(Guid unitId, bool lowStockOnly, CancellationToken cancellationToken)
    {
        currentUser.EnsureUnitAccess(unitId);
        await EnsureUnitExistsAsync(unitId, cancellationToken);

        var items = db.InventoryItems.AsNoTracking().Where(item => item.UnitId == unitId);
        if (lowStockOnly)
        {
            items = items.Where(item => item.Quantity <= item.MinimumQuantity);
        }

        return await items
            .Join(db.Products, item => item.ProductId, product => product.Id, (item, product) => new { item, product })
            .OrderBy(row => row.product.Name)
            .Select(row => new InventoryItemResponse(
                row.item.UnitId,
                row.item.ProductId,
                row.product.Sku,
                row.product.Name,
                row.item.Quantity,
                row.item.MinimumQuantity,
                row.item.Quantity <= row.item.MinimumQuantity,
                row.item.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<RegisteredStockMovementResponse> RegisterMovementAsync(
        Guid unitId,
        RegisterStockMovementRequest request,
        CancellationToken cancellationToken)
    {
        currentUser.EnsureUnitAccess(unitId);
        await EnsureUnitExistsAsync(unitId, cancellationToken);
        var userId = currentUser.RequireUserId();
        var type = request.Type!.Value;
        var quantity = request.Quantity!.Value;
        var now = timeProvider.GetUtcNow();

        var item = await db.InventoryItems.AsNoTracking().FirstOrDefaultAsync(
            candidate => candidate.UnitId == unitId && candidate.ProductId == request.ProductId,
            cancellationToken) ?? throw DomainException.NotFound(
                ErrorCodes.InventoryItemNotFound,
                "This product has no stock record in the unit. Offer the product in the unit first.");

        var result = await db.ExecuteInTransactionAsync(
            async token =>
            {
                var delta = await ApplyAsync(unitId, request.ProductId, type, quantity, item.Quantity, now, token);
                if (request.MinimumQuantity.HasValue)
                {
                    await db.InventoryItems
                        .Where(candidate => candidate.UnitId == unitId && candidate.ProductId == request.ProductId)
                        .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.MinimumQuantity, request.MinimumQuantity.Value), token);
                }

                var movement = new InventoryMovement(unitId, request.ProductId, type, delta, request.Reason.Trim(), null, userId, now);
                db.InventoryMovements.Add(movement);
                var updated = await db.InventoryItems
                    .AsNoTracking()
                    .Where(candidate => candidate.UnitId == unitId && candidate.ProductId == request.ProductId)
                    .Select(candidate => new { candidate.Quantity, candidate.MinimumQuantity })
                    .FirstAsync(token);
                auditTrail.Record(
                    AuditAction.StockAdjusted,
                    nameof(InventoryItem),
                    $"{unitId}:{request.ProductId}",
                    unitId,
                    request.Reason.Trim(),
                    new { movementId = movement.Id, type, quantityDelta = delta, newQuantity = updated.Quantity, updated.MinimumQuantity });
                await db.SaveChangesAsync(token);
                return new RegisteredStockMovementResponse(ToResponse(movement), updated.Quantity, updated.Quantity <= updated.MinimumQuantity);
            },
            cancellationToken);

        await menuCache.InvalidateUnitAsync(unitId, cancellationToken);
        return result;
    }

    public async Task<PagedResponse<StockMovementResponse>> ListMovementsAsync(
        Guid unitId,
        StockMovementQuery query,
        CancellationToken cancellationToken)
    {
        currentUser.EnsureUnitAccess(unitId);
        await EnsureUnitExistsAsync(unitId, cancellationToken);

        var movements = db.InventoryMovements.AsNoTracking().Where(movement => movement.UnitId == unitId);
        if (query.ProductId.HasValue)
        {
            movements = movements.Where(movement => movement.ProductId == query.ProductId);
        }

        if (query.Type.HasValue)
        {
            movements = movements.Where(movement => movement.Type == query.Type);
        }

        if (query.From.HasValue)
        {
            movements = movements.Where(movement => movement.OccurredAt >= query.From);
        }

        if (query.To.HasValue)
        {
            movements = movements.Where(movement => movement.OccurredAt <= query.To);
        }

        var page = await movements
            .OrderByDescending(movement => movement.OccurredAt)
            .ThenByDescending(movement => movement.Id)
            .ToPagedResponseAsync(query.Paging, cancellationToken);
        return new PagedResponse<StockMovementResponse>(page.Items.Select(ToResponse).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    private async Task<int> ApplyAsync(
        Guid unitId,
        Guid productId,
        InventoryMovementType type,
        int quantity,
        int currentQuantity,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        switch (type)
        {
            case InventoryMovementType.Entry:
                await stockLedger.IncreaseAsync(unitId, productId, quantity, now, cancellationToken);
                return quantity;
            case InventoryMovementType.Loss:
                if (!await stockLedger.TryDecreaseAsync(unitId, productId, quantity, now, cancellationToken))
                {
                    throw DomainException.Conflict(
                        ErrorCodes.InsufficientStock,
                        "The loss is greater than the quantity in stock.",
                        new Dictionary<string, object?> { ["productId"] = productId, ["requested"] = quantity });
                }

                return -quantity;
            default:
                var expected = currentQuantity;
                for (var attempt = 0; attempt < MaximumAdjustmentAttempts; attempt++)
                {
                    if (await stockLedger.TrySetAsync(unitId, productId, expected, quantity, now, cancellationToken))
                    {
                        return quantity - expected;
                    }

                    expected = await db.InventoryItems
                        .AsNoTracking()
                        .Where(item => item.UnitId == unitId && item.ProductId == productId)
                        .Select(item => item.Quantity)
                        .FirstAsync(cancellationToken);
                }

                throw DomainException.Conflict(ErrorCodes.ConcurrencyConflict, "Stock changed concurrently. Please try again.");
        }
    }

    private async Task EnsureUnitExistsAsync(Guid unitId, CancellationToken cancellationToken)
    {
        if (!await db.Units.AnyAsync(unit => unit.Id == unitId, cancellationToken))
        {
            throw UnitService.UnitNotFound();
        }
    }

    private static StockMovementResponse ToResponse(InventoryMovement movement) => new(
        movement.Id,
        movement.UnitId,
        movement.ProductId,
        movement.Type,
        movement.QuantityDelta,
        movement.Reason,
        movement.OrderId,
        movement.UserId,
        movement.OccurredAt);
}

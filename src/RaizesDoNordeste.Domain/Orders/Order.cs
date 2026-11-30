using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Orders;

public sealed class Order
{
    public const int MaximumItems = 30;
    public const int MaximumQuantityPerItem = 20;

    private readonly List<OrderItem> _items = [];
    private readonly List<OrderStatusHistory> _statusHistory = [];

    private Order()
    {
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public Guid UnitId { get; private set; }

    public Guid? CustomerId { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public OrderChannel Channel { get; private set; }

    public OrderStatus Status { get; private set; }

    public decimal Subtotal { get; private set; }

    public PromotionDiscountSource PromotionDiscountSource { get; private set; }

    public decimal PromotionDiscountPercent { get; private set; }

    public decimal PromotionDiscountAmount { get; private set; }

    public Guid? CampaignId { get; private set; }

    public int PointsRedeemed { get; private set; }

    public decimal PointsDiscountAmount { get; private set; }

    public decimal ManualDiscountAmount { get; private set; }

    public string? ManualDiscountReason { get; private set; }

    public decimal Total { get; private set; }

    public int PointsEarned { get; private set; }

    public string IdempotencyKey { get; private set; } = string.Empty;

    public string IdempotencyFingerprint { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? PaidAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public string? CancellationReason { get; private set; }

    public uint Version { get; private set; }

    public IReadOnlyCollection<OrderItem> Items => _items;

    public IReadOnlyCollection<OrderStatusHistory> StatusHistory => _statusHistory;

    public static Order Create(
        Guid unitId,
        Guid? customerId,
        Guid createdByUserId,
        OrderChannel channel,
        IReadOnlyCollection<OrderLine> lines,
        PromotionDiscount promotion,
        int pointsRedeemed,
        decimal pointsDiscountAmount,
        string idempotencyKey,
        string idempotencyFingerprint,
        DateTimeOffset now)
    {
        if (lines.Count is 0 or > MaximumItems)
        {
            throw DomainException.Validation(ErrorCodes.ValidationFailed, $"An order must have between 1 and {MaximumItems} items.");
        }

        var order = new Order
        {
            Id = EntityId.New(),
            Code = PickupCode.Generate(),
            UnitId = unitId,
            CustomerId = customerId,
            CreatedByUserId = createdByUserId,
            Channel = channel,
            Status = OrderStatus.AwaitingPayment,
            PromotionDiscountSource = promotion.Source,
            PromotionDiscountPercent = promotion.Percent,
            CampaignId = promotion.CampaignId,
            PointsRedeemed = pointsRedeemed,
            IdempotencyKey = idempotencyKey,
            IdempotencyFingerprint = idempotencyFingerprint,
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var line in lines)
        {
            order._items.Add(new OrderItem(order.Id, line));
        }

        order.Subtotal = Money.Round(order._items.Sum(item => item.LineTotal));
        order.ApplyTotals(DiscountPolicy.Calculate(order.Subtotal, promotion.Percent, Money.Round(pointsDiscountAmount), 0m));
        order._statusHistory.Add(new OrderStatusHistory(order.Id, null, OrderStatus.AwaitingPayment, createdByUserId, null, now));
        return order;
    }

    public void MarkPaid(DateTimeOffset now)
    {
        Transition(OrderStatus.Paid, null, null, now);
        PaidAt = now;
    }

    public void ChangeStatus(OrderStatus target, Guid actorUserId, string? pickupCode, DateTimeOffset now)
    {
        if (target is OrderStatus.Paid or OrderStatus.Cancelled or OrderStatus.AwaitingPayment)
        {
            throw DomainException.Conflict(
                ErrorCodes.InvalidStatusTransition,
                $"Status {target.ToUpperSnakeCase()} cannot be set manually.",
                TransitionDetails(target));
        }

        EnsureCanTransition(target);

        if (target == OrderStatus.Delivered && Channel != OrderChannel.Counter && !PickupCode.Matches(Code, pickupCode))
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidPickupCode, "The pickup code does not match this order.");
        }

        Transition(target, actorUserId, null, now);
    }

    public void Cancel(Guid? actorUserId, string reason, DateTimeOffset now)
    {
        Transition(OrderStatus.Cancelled, actorUserId, reason, now);
        CancelledAt = now;
        CancellationReason = reason;
    }

    public void ApplyManualDiscount(decimal amount, string reason, DateTimeOffset now)
    {
        if (Status != OrderStatus.AwaitingPayment)
        {
            throw DomainException.Conflict(ErrorCodes.OrderNotAwaitingPayment, "Manual discounts can only be applied to orders awaiting payment.");
        }

        ApplyTotals(DiscountPolicy.Calculate(Subtotal, PromotionDiscountPercent, PointsDiscountAmount, Money.Round(amount)));
        ManualDiscountReason = reason;
        UpdatedAt = now;
    }

    public void RecordPaymentRequest(DateTimeOffset now) => UpdatedAt = now;

    public void RecordPointsEarned(int points) => PointsEarned = points;

    public void ClearPointsEarned() => PointsEarned = 0;

    public bool CanTransitionTo(OrderStatus target) => OrderStateMachine.CanTransition(Status, target);

    public void EnsureCanTransition(OrderStatus target)
    {
        if (!OrderStateMachine.CanTransition(Status, target))
        {
            throw DomainException.Conflict(
                ErrorCodes.InvalidStatusTransition,
                $"Order cannot move from {Status.ToUpperSnakeCase()} to {target.ToUpperSnakeCase()}.",
                TransitionDetails(target));
        }
    }

    private void Transition(OrderStatus target, Guid? actorUserId, string? reason, DateTimeOffset now)
    {
        EnsureCanTransition(target);
        _statusHistory.Add(new OrderStatusHistory(Id, Status, target, actorUserId, reason, now));
        Status = target;
        UpdatedAt = now;
    }

    private void ApplyTotals(OrderTotals totals)
    {
        Subtotal = totals.Subtotal;
        PromotionDiscountAmount = totals.PromotionDiscountAmount;
        PointsDiscountAmount = totals.PointsDiscountAmount;
        ManualDiscountAmount = totals.ManualDiscountAmount;
        Total = totals.Total;
    }

    private Dictionary<string, object?> TransitionDetails(OrderStatus target) => new()
    {
        ["currentStatus"] = Status,
        ["targetStatus"] = target
    };
}

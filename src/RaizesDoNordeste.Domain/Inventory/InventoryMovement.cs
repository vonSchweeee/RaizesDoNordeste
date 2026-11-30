using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Inventory;

public sealed class InventoryMovement
{
    private InventoryMovement()
    {
    }

    public InventoryMovement(
        Guid unitId,
        Guid productId,
        InventoryMovementType type,
        int quantityDelta,
        string? reason,
        Guid? orderId,
        Guid? userId,
        DateTimeOffset occurredAt)
    {
        Id = EntityId.New();
        UnitId = unitId;
        ProductId = productId;
        Type = type;
        QuantityDelta = quantityDelta;
        Reason = reason;
        OrderId = orderId;
        UserId = userId;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; private set; }

    public Guid UnitId { get; private set; }

    public Guid ProductId { get; private set; }

    public InventoryMovementType Type { get; private set; }

    public int QuantityDelta { get; private set; }

    public string? Reason { get; private set; }

    public Guid? OrderId { get; private set; }

    public Guid? UserId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }
}

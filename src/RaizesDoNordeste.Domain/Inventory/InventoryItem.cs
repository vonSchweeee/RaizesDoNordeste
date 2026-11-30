namespace RaizesDoNordeste.Domain.Inventory;

public sealed class InventoryItem
{
    private InventoryItem()
    {
    }

    public InventoryItem(Guid unitId, Guid productId, int quantity, int minimumQuantity, DateTimeOffset now)
    {
        UnitId = unitId;
        ProductId = productId;
        Quantity = quantity;
        MinimumQuantity = minimumQuantity;
        UpdatedAt = now;
    }

    public Guid UnitId { get; private set; }

    public Guid ProductId { get; private set; }

    public int Quantity { get; private set; }

    public int MinimumQuantity { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool IsLow => Quantity <= MinimumQuantity;

    public void SetMinimumQuantity(int minimumQuantity, DateTimeOffset now)
    {
        MinimumQuantity = minimumQuantity;
        UpdatedAt = now;
    }
}

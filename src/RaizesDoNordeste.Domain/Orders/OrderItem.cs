using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Orders;

public sealed class OrderItem
{
    private OrderItem()
    {
    }

    internal OrderItem(Guid orderId, OrderLine line)
    {
        Id = EntityId.New();
        OrderId = orderId;
        ProductId = line.ProductId;
        ProductName = line.ProductName;
        UnitPrice = Money.Round(line.UnitPrice);
        Quantity = line.Quantity;
        Notes = string.IsNullOrWhiteSpace(line.Notes) ? null : line.Notes.Trim();
        LineTotal = Money.Round(UnitPrice * Quantity);
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid ProductId { get; private set; }

    public string ProductName { get; private set; } = string.Empty;

    public decimal UnitPrice { get; private set; }

    public int Quantity { get; private set; }

    public string? Notes { get; private set; }

    public decimal LineTotal { get; private set; }
}

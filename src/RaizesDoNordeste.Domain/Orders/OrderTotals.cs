namespace RaizesDoNordeste.Domain.Orders;

public sealed record OrderTotals(
    decimal Subtotal,
    decimal PromotionDiscountAmount,
    decimal PointsDiscountAmount,
    decimal ManualDiscountAmount,
    decimal Total)
{
    public decimal TotalDiscount => PromotionDiscountAmount + PointsDiscountAmount + ManualDiscountAmount;
}

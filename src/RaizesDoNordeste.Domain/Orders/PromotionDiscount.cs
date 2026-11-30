namespace RaizesDoNordeste.Domain.Orders;

public sealed record PromotionDiscount(PromotionDiscountSource Source, decimal Percent, Guid? CampaignId)
{
    public static PromotionDiscount None { get; } = new(PromotionDiscountSource.None, 0m, null);

    public static PromotionDiscount Best(PromotionDiscount first, PromotionDiscount second) =>
        second.Percent > first.Percent ? second : first;
}

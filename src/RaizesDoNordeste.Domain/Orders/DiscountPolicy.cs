using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Orders;

public static class DiscountPolicy
{
    public const decimal MaximumDiscountRatio = 0.50m;

    public static decimal MaximumDiscount(decimal subtotal) => Money.Round(subtotal * MaximumDiscountRatio);

    public static OrderTotals Calculate(decimal subtotal, decimal promotionPercent, decimal pointsDiscount, decimal manualDiscount)
    {
        var promotionAmount = Money.Round(subtotal * promotionPercent / 100m);
        var totalDiscount = promotionAmount + pointsDiscount + manualDiscount;
        var maximumDiscount = MaximumDiscount(subtotal);
        if (totalDiscount > maximumDiscount)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.DiscountLimitExceeded,
                $"Total discount {totalDiscount:0.00} exceeds the limit of {MaximumDiscountRatio:P0} of the subtotal ({maximumDiscount:0.00}).",
                new Dictionary<string, object?>
                {
                    ["requestedDiscount"] = totalDiscount,
                    ["maximumDiscount"] = maximumDiscount
                });
        }

        return new OrderTotals(subtotal, promotionAmount, pointsDiscount, manualDiscount, Money.Round(subtotal - totalDiscount));
    }
}

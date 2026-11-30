using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Catalog;

public static class FranchisePricing
{
    public const decimal MaximumDeviation = 0.20m;

    public static bool IsWithinBand(decimal basePrice, decimal price) =>
        price >= Money.Round(basePrice * (1 - MaximumDeviation)) &&
        price <= Money.Round(basePrice * (1 + MaximumDeviation));

    public static void EnsureWithinBand(decimal basePrice, decimal price)
    {
        if (!IsWithinBand(basePrice, price))
        {
            throw DomainException.BusinessRule(
                ErrorCodes.PriceOutOfFranchiseBand,
                $"Unit price must stay within {MaximumDeviation:P0} of the franchise base price {basePrice:0.00}.",
                new Dictionary<string, object?>
                {
                    ["basePrice"] = basePrice,
                    ["minimumPrice"] = Money.Round(basePrice * (1 - MaximumDeviation)),
                    ["maximumPrice"] = Money.Round(basePrice * (1 + MaximumDeviation))
                });
        }
    }
}

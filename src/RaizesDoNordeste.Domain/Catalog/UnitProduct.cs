using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Units;

namespace RaizesDoNordeste.Domain.Catalog;

public sealed class UnitProduct
{
    private UnitProduct()
    {
    }

    public UnitProduct(Guid unitId, Guid productId)
    {
        UnitId = unitId;
        ProductId = productId;
        IsAvailable = true;
    }

    public Guid UnitId { get; private set; }

    public Guid ProductId { get; private set; }

    public decimal? PriceOverride { get; private set; }

    public bool IsAvailable { get; private set; }

    public string? RegionalNotes { get; private set; }

    public Product Product { get; private set; } = null!;

    public void Configure(Product product, decimal? priceOverride, string? regionalNotes, bool isAvailable)
    {
        if (priceOverride.HasValue)
        {
            FranchisePricing.EnsureWithinBand(product.BasePrice, priceOverride.Value);
        }

        PriceOverride = priceOverride.HasValue ? Money.Round(priceOverride.Value) : null;
        RegionalNotes = string.IsNullOrWhiteSpace(regionalNotes) ? null : regionalNotes.Trim();
        IsAvailable = isAvailable;
    }

    public void SetAvailability(bool isAvailable) => IsAvailable = isAvailable;

    public decimal EffectivePrice(Product product) => PriceOverride ?? product.BasePrice;

    public bool IsOnMenu(Unit unit, Product product, int localMonth) =>
        product.IsActive &&
        IsAvailable &&
        (!product.RequiresFullKitchen || unit.SupportsFullKitchenProducts) &&
        product.IsInSeason(localMonth);
}

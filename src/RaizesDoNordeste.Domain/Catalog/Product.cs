using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Catalog;

public sealed class Product
{
    private Product()
    {
    }

    public Product(
        string sku,
        string name,
        string description,
        ProductCategory category,
        decimal basePrice,
        bool requiresFullKitchen,
        int? seasonStartMonth,
        int? seasonEndMonth,
        DateTimeOffset now,
        Guid? id = null)
    {
        Id = id ?? EntityId.New();
        Sku = sku.ToUpperInvariant();
        CreatedAt = now;
        Update(name, description, category, basePrice, requiresFullKitchen, seasonStartMonth, seasonEndMonth, true, now);
    }

    public Guid Id { get; private set; }

    public string Sku { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public ProductCategory Category { get; private set; }

    public decimal BasePrice { get; private set; }

    public bool RequiresFullKitchen { get; private set; }

    public int? SeasonStartMonth { get; private set; }

    public int? SeasonEndMonth { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool IsSeasonal => SeasonStartMonth.HasValue && SeasonEndMonth.HasValue;

    public void Update(
        string name,
        string description,
        ProductCategory category,
        decimal basePrice,
        bool requiresFullKitchen,
        int? seasonStartMonth,
        int? seasonEndMonth,
        bool isActive,
        DateTimeOffset now)
    {
        if ((seasonStartMonth is null) != (seasonEndMonth is null))
        {
            throw DomainException.Validation(ErrorCodes.ValidationFailed, "Season start and end months must be informed together.");
        }

        Name = name;
        Description = description;
        Category = category;
        BasePrice = Money.Round(basePrice);
        RequiresFullKitchen = requiresFullKitchen;
        SeasonStartMonth = seasonStartMonth;
        SeasonEndMonth = seasonEndMonth;
        IsActive = isActive;
        UpdatedAt = now;
    }

    public bool IsInSeason(int month) => SeasonalWindow.Contains(SeasonStartMonth, SeasonEndMonth, month);
}

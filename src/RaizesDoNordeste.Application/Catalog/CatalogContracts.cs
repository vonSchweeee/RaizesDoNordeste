using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Catalog;

namespace RaizesDoNordeste.Application.Catalog;

public sealed record CreateProductRequest(
    string Sku,
    string Name,
    string? Description,
    ProductCategory? Category,
    decimal? BasePrice,
    bool? RequiresFullKitchen,
    int? SeasonStartMonth,
    int? SeasonEndMonth);

public sealed record UpdateProductRequest(
    string Name,
    string? Description,
    ProductCategory? Category,
    decimal? BasePrice,
    bool? RequiresFullKitchen,
    int? SeasonStartMonth,
    int? SeasonEndMonth,
    bool? IsActive);

public sealed record ProductQuery(ProductCategory? Category, string? Search, bool? IncludeInactive, int? Page, int? PageSize)
{
    public PagedRequest Paging => new(Page, PageSize);
}

public sealed record ProductResponse(
    Guid Id,
    string Sku,
    string Name,
    string Description,
    ProductCategory Category,
    decimal BasePrice,
    decimal MinimumUnitPrice,
    decimal MaximumUnitPrice,
    bool RequiresFullKitchen,
    int? SeasonStartMonth,
    int? SeasonEndMonth,
    bool IsActive,
    DateTimeOffset UpdatedAt);

public sealed record UpsertOfferingRequest(decimal? PriceOverride, string? RegionalNotes, bool? IsAvailable, int? MinimumStock);

public sealed record SetOfferingAvailabilityRequest(bool? IsAvailable);

public sealed record OfferingResponse(
    Guid UnitId,
    Guid ProductId,
    string Sku,
    string ProductName,
    ProductCategory Category,
    decimal BasePrice,
    decimal? PriceOverride,
    decimal EffectivePrice,
    string? RegionalNotes,
    bool IsAvailable,
    bool IsOnMenu,
    int StockQuantity,
    int MinimumStock);

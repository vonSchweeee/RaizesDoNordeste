using RaizesDoNordeste.Domain.Catalog;

namespace RaizesDoNordeste.Application.Menu;

public sealed record MenuResponse(
    Guid UnitId,
    string UnitName,
    bool IsOpenNow,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<MenuItemResponse> Items);

public sealed record MenuItemResponse(
    Guid ProductId,
    string Sku,
    string Name,
    string Description,
    ProductCategory Category,
    decimal Price,
    string? RegionalNotes,
    bool IsSeasonal,
    bool InStock);

using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Inventory;

namespace RaizesDoNordeste.Application.Inventory;

public sealed record InventoryItemResponse(
    Guid UnitId,
    Guid ProductId,
    string Sku,
    string ProductName,
    int Quantity,
    int MinimumQuantity,
    bool IsLow,
    DateTimeOffset UpdatedAt);

public sealed record RegisterStockMovementRequest(
    Guid ProductId,
    InventoryMovementType? Type,
    int? Quantity,
    string Reason,
    int? MinimumQuantity);

public sealed record StockMovementResponse(
    Guid Id,
    Guid UnitId,
    Guid ProductId,
    InventoryMovementType Type,
    int QuantityDelta,
    string? Reason,
    Guid? OrderId,
    Guid? UserId,
    DateTimeOffset OccurredAt);

public sealed record RegisteredStockMovementResponse(StockMovementResponse Movement, int NewQuantity, bool IsLow);

public sealed record StockMovementQuery(
    Guid? ProductId,
    InventoryMovementType? Type,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int? Page,
    int? PageSize)
{
    public PagedRequest Paging => new(Page, PageSize);
}

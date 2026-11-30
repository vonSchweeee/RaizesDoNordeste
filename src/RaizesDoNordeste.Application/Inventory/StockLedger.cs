using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;

namespace RaizesDoNordeste.Application.Inventory;

public sealed class StockLedger(IAppDbContext db)
{
    public async Task<bool> TryDecreaseAsync(Guid unitId, Guid productId, int quantity, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var affected = await db.InventoryItems
            .Where(item => item.UnitId == unitId && item.ProductId == productId && item.Quantity >= quantity)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.Quantity, item => item.Quantity - quantity)
                    .SetProperty(item => item.UpdatedAt, now),
                cancellationToken);
        return affected == 1;
    }

    public async Task<bool> IncreaseAsync(Guid unitId, Guid productId, int quantity, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var affected = await db.InventoryItems
            .Where(item => item.UnitId == unitId && item.ProductId == productId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.Quantity, item => item.Quantity + quantity)
                    .SetProperty(item => item.UpdatedAt, now),
                cancellationToken);
        return affected == 1;
    }

    public async Task<bool> TrySetAsync(
        Guid unitId,
        Guid productId,
        int expectedQuantity,
        int targetQuantity,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var affected = await db.InventoryItems
            .Where(item => item.UnitId == unitId && item.ProductId == productId && item.Quantity == expectedQuantity)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.Quantity, targetQuantity)
                    .SetProperty(item => item.UpdatedAt, now),
                cancellationToken);
        return affected == 1;
    }
}

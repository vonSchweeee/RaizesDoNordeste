using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Units;

namespace RaizesDoNordeste.Application.Menu;

public sealed class MenuService(
    IAppDbContext db,
    HybridCache cache,
    IOptions<MenuOptions> options,
    TimeProvider timeProvider)
{
    public async Task<MenuResponse> GetMenuAsync(Guid unitId, CancellationToken cancellationToken)
    {
        var duration = TimeSpan.FromSeconds(Math.Max(1, options.Value.CacheSeconds));
        var menu = await cache.GetOrCreateAsync(
            MenuCache.KeyFor(unitId),
            (Service: this, UnitId: unitId),
            static (state, token) => new ValueTask<MenuResponse?>(state.Service.BuildAsync(state.UnitId, token)),
            new HybridCacheEntryOptions { Expiration = duration, LocalCacheExpiration = duration },
            [MenuCache.AllMenusTag, MenuCache.TagFor(unitId)],
            cancellationToken);
        return menu ?? throw UnitService.UnitNotFound();
    }

    private async Task<MenuResponse?> BuildAsync(Guid unitId, CancellationToken cancellationToken)
    {
        var unit = await db.Units.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == unitId && candidate.IsActive, cancellationToken);
        if (unit is null)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();
        var localMonth = unit.ToLocalTime(now).Month;
        var offerings = await db.UnitProducts
            .AsNoTracking()
            .Include(offering => offering.Product)
            .Where(offering => offering.UnitId == unitId && offering.IsAvailable && offering.Product.IsActive)
            .ToListAsync(cancellationToken);
        var stock = await db.InventoryItems
            .AsNoTracking()
            .Where(item => item.UnitId == unitId)
            .ToDictionaryAsync(item => item.ProductId, item => item.Quantity, cancellationToken);

        var items = offerings
            .Where(offering => offering.IsOnMenu(unit, offering.Product, localMonth))
            .OrderBy(offering => offering.Product.Category)
            .ThenBy(offering => offering.Product.Name)
            .Select(offering => new MenuItemResponse(
                offering.ProductId,
                offering.Product.Sku,
                offering.Product.Name,
                offering.Product.Description,
                offering.Product.Category,
                offering.EffectivePrice(offering.Product),
                offering.RegionalNotes,
                offering.Product.IsSeasonal,
                stock.GetValueOrDefault(offering.ProductId) > 0))
            .ToList();

        return new MenuResponse(unit.Id, unit.Name, unit.IsOpenAt(now), now, items);
    }
}

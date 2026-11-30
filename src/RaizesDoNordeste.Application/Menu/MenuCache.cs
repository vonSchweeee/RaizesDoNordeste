using Microsoft.Extensions.Caching.Hybrid;

namespace RaizesDoNordeste.Application.Menu;

public sealed class MenuCache(HybridCache cache)
{
    public const string AllMenusTag = "menu";

    public static string KeyFor(Guid unitId) => $"menu:{unitId:N}";

    public static string TagFor(Guid unitId) => $"menu-unit:{unitId:N}";

    public ValueTask InvalidateUnitAsync(Guid unitId, CancellationToken cancellationToken) =>
        cache.RemoveByTagAsync(TagFor(unitId), cancellationToken);

    public ValueTask InvalidateAllAsync(CancellationToken cancellationToken) =>
        cache.RemoveByTagAsync(AllMenusTag, cancellationToken);
}

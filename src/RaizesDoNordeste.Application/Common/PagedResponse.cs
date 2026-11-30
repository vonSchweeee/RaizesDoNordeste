using Microsoft.EntityFrameworkCore;

namespace RaizesDoNordeste.Application.Common;

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public static class PagingExtensions
{
    public static async Task<PagedResponse<T>> ToPagedResponseAsync<T>(
        this IQueryable<T> query,
        PagedRequest paging,
        CancellationToken cancellationToken)
    {
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip(paging.Skip).Take(paging.SafePageSize).ToListAsync(cancellationToken);
        return new PagedResponse<T>(items, paging.SafePage, paging.SafePageSize, totalCount);
    }
}

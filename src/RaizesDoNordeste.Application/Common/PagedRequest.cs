namespace RaizesDoNordeste.Application.Common;

public sealed record PagedRequest(int? Page, int? PageSize)
{
    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;

    public int SafePage => Page is > 0 ? Page.Value : 1;

    public int SafePageSize => PageSize switch
    {
        null or < 1 => DefaultPageSize,
        > MaximumPageSize => MaximumPageSize,
        _ => PageSize.Value
    };

    public int Skip => (SafePage - 1) * SafePageSize;
}

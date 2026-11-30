namespace RaizesDoNordeste.Domain.Catalog;

public static class SeasonalWindow
{
    public static bool Contains(int? startMonth, int? endMonth, int month)
    {
        if (startMonth is null || endMonth is null)
        {
            return true;
        }

        var start = startMonth.Value;
        var end = endMonth.Value;
        return start <= end
            ? month >= start && month <= end
            : month >= start || month <= end;
    }
}

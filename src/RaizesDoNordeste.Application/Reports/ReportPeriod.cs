using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Application.Reports;

public sealed record ReportPeriod(DateOnly From, DateOnly To, string TimeZoneId, DateTimeOffset StartUtc, DateTimeOffset EndUtcExclusive)
{
    public ReportPeriodResponse ToResponse() => new(From, To, TimeZoneId);

    public static ReportPeriod Resolve(DateOnly? from, DateOnly? to, ReportingOptions options, DateTimeOffset now)
    {
        var today = Clock.LocalDate(now, options.TimeZoneId);
        var end = to ?? today;
        var start = from ?? end.AddDays(-(options.DefaultPeriodDays - 1));
        if (start > end)
        {
            throw DomainException.Validation(ErrorCodes.InvalidReportPeriod, "'from' must be on or before 'to'.");
        }

        if (end.DayNumber - start.DayNumber + 1 > options.MaximumPeriodDays)
        {
            throw DomainException.Validation(
                ErrorCodes.InvalidReportPeriod,
                $"The period cannot be longer than {options.MaximumPeriodDays} days.");
        }

        return new ReportPeriod(
            start,
            end,
            options.TimeZoneId,
            Clock.StartOfLocalDayUtc(start, options.TimeZoneId),
            Clock.StartOfLocalDayUtc(end.AddDays(1), options.TimeZoneId));
    }

    public static ReportPeriod ForMonth(int year, int month, ReportingOptions options)
    {
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        return new ReportPeriod(
            start,
            end,
            options.TimeZoneId,
            Clock.StartOfLocalDayUtc(start, options.TimeZoneId),
            Clock.StartOfLocalDayUtc(end.AddDays(1), options.TimeZoneId));
    }
}

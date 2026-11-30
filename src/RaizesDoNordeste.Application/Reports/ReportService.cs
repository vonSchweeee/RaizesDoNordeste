using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Orders;
using RaizesDoNordeste.Application.Units;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Application.Reports;

public sealed class ReportService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IOptions<ReportingOptions> options,
    TimeProvider timeProvider)
{
    private const int DefaultTop = 10;
    private const int MaximumTop = 50;
    private const string CsvLineEnd = "\r\n";

    public async Task<SalesReportResponse> GetSalesAsync(SalesReportQuery query, CancellationToken cancellationToken)
    {
        var unitId = currentUser.ScopedUnitId(query.UnitId);
        var period = ResolvePeriod(query.From, query.To);
        var grouping = query.GroupBy ?? ReportGrouping.Unit;

        var rows = await PaidOrders(period, unitId)
            .Join(db.Units, order => order.UnitId, unit => unit.Id, (order, unit) => new { order, unit })
            .GroupBy(row => new { row.unit.Id, row.unit.Name, row.unit.Region })
            .Select(group => new
            {
                group.Key.Id,
                group.Key.Name,
                group.Key.Region,
                Orders = group.Count(),
                Gross = group.Sum(row => row.order.Subtotal),
                Discounts = group.Sum(row => row.order.PromotionDiscountAmount + row.order.PointsDiscountAmount + row.order.ManualDiscountAmount),
                Net = group.Sum(row => row.order.Total)
            })
            .ToListAsync(cancellationToken);

        var reportRows = grouping == ReportGrouping.Unit
            ? rows.Select(row => Row(row.Id.ToString(), row.Name, row.Orders, row.Gross, row.Discounts, row.Net)).ToList()
            : rows
                .GroupBy(row => row.Region)
                .Select(group => Row(
                    group.Key.ToUpperSnakeCase(),
                    group.Key.ToString(),
                    group.Sum(row => row.Orders),
                    group.Sum(row => row.Gross),
                    group.Sum(row => row.Discounts),
                    group.Sum(row => row.Net)))
                .ToList();

        var ordered = reportRows.OrderByDescending(row => row.NetRevenue).ThenBy(row => row.Label).ToList();
        var totals = Row(
            "TOTAL",
            "Total",
            ordered.Sum(row => row.Orders),
            ordered.Sum(row => row.GrossRevenue),
            ordered.Sum(row => row.Discounts),
            ordered.Sum(row => row.NetRevenue));
        return new SalesReportResponse(period.ToResponse(), grouping, ordered, totals);
    }

    public async Task<string> ExportSalesCsvAsync(SalesReportQuery query, CancellationToken cancellationToken)
    {
        var report = await GetSalesAsync(query, cancellationToken);
        var csv = new StringBuilder();
        csv.Append("key,label,orders,gross_revenue,discounts,net_revenue,average_ticket").Append(CsvLineEnd);
        foreach (var row in report.Rows.Append(report.Totals))
        {
            csv.Append(string.Join(
                ',',
                Escape(row.Key),
                Escape(row.Label),
                row.Orders.ToString(CultureInfo.InvariantCulture),
                row.GrossRevenue.ToString("0.00", CultureInfo.InvariantCulture),
                row.Discounts.ToString("0.00", CultureInfo.InvariantCulture),
                row.NetRevenue.ToString("0.00", CultureInfo.InvariantCulture),
                row.AverageTicket.ToString("0.00", CultureInfo.InvariantCulture))).Append(CsvLineEnd);
        }

        return csv.ToString();
    }

    public async Task<TopProductsResponse> GetTopProductsAsync(TopProductsQuery query, CancellationToken cancellationToken)
    {
        var unitId = currentUser.ScopedUnitId(query.UnitId);
        var period = ResolvePeriod(query.From, query.To);
        var top = Math.Clamp(query.Top ?? DefaultTop, 1, MaximumTop);

        var orders = PaidOrders(period, unitId);
        if (query.Region.HasValue)
        {
            var unitIds = db.Units.Where(unit => unit.Region == query.Region).Select(unit => unit.Id);
            orders = orders.Where(order => unitIds.Contains(order.UnitId));
        }

        var products = await orders
            .SelectMany(order => order.Items)
            .GroupBy(item => item.ProductId)
            .Select(group => new
            {
                ProductId = group.Key,
                ProductName = group.Max(item => item.ProductName),
                Quantity = group.Sum(item => item.Quantity),
                Revenue = group.Sum(item => item.LineTotal),
                Orders = group.Select(item => item.OrderId).Distinct().Count()
            })
            .OrderByDescending(row => row.Quantity)
            .ThenByDescending(row => row.Revenue)
            .Take(top)
            .ToListAsync(cancellationToken);

        return new TopProductsResponse(
            period.ToResponse(),
            products
                .Select((row, index) => new TopProductRow(index + 1, row.ProductId, row.ProductName!, row.Quantity, row.Revenue, row.Orders))
                .ToList());
    }

    public async Task<FinancialReportResponse> GetFinancialAsync(FinancialReportQuery query, CancellationToken cancellationToken)
    {
        var unitId = currentUser.ScopedUnitId(query.UnitId);
        var period = ResolvePeriod(query.From, query.To);
        var paid = PaidOrders(period, unitId);

        var summary = await paid
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Orders = group.Count(),
                Gross = group.Sum(order => order.Subtotal),
                Net = group.Sum(order => order.Total),
                Tier = group.Sum(order => order.PromotionDiscountSource == PromotionDiscountSource.LoyaltyTier ? order.PromotionDiscountAmount : 0m),
                Campaign = group.Sum(order => order.PromotionDiscountSource == PromotionDiscountSource.Campaign ? order.PromotionDiscountAmount : 0m),
                Points = group.Sum(order => order.PointsDiscountAmount),
                Manual = group.Sum(order => order.ManualDiscountAmount)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var cancelled = db.Orders.AsNoTracking().Where(order =>
            order.Status == OrderStatus.Cancelled &&
            order.CancelledAt >= period.StartUtc &&
            order.CancelledAt < period.EndUtcExclusive &&
            (unitId == null || order.UnitId == unitId));
        var cancellations = new CancellationSummary(
            await cancelled.CountAsync(cancellationToken),
            await cancelled.CountAsync(order => order.PaidAt != null, cancellationToken),
            await cancelled.CountAsync(order => order.CancellationReason == OrderCancellation.PaymentTimeoutReason, cancellationToken),
            await cancelled.Where(order => order.PaidAt != null).SumAsync(order => order.Total, cancellationToken));

        var unitOrders = db.Orders.AsNoTracking().Where(order => unitId == null || order.UnitId == unitId).Select(order => order.Id);
        var payments = db.Payments.AsNoTracking().Where(payment => unitOrders.Contains(payment.OrderId));
        var refunded = payments.Where(payment =>
            payment.Status == PaymentStatus.Refunded &&
            payment.RefundedAt >= period.StartUtc &&
            payment.RefundedAt < period.EndUtcExclusive);
        var refundPending = payments.Where(payment => payment.Status == PaymentStatus.RefundPending);
        var refunds = new RefundSummary(
            await refunded.CountAsync(cancellationToken),
            await refunded.SumAsync(payment => payment.Amount, cancellationToken),
            await refundPending.CountAsync(cancellationToken),
            await refundPending.SumAsync(payment => payment.Amount, cancellationToken));

        var byMethod = await payments
            .Join(paid, payment => payment.OrderId, order => order.Id, (payment, order) => new { Payment = payment, order.PaidAt })
            .Where(row => row.Payment.CompletedAt == row.PaidAt &&
                          (row.Payment.Status == PaymentStatus.Approved || row.Payment.Status == PaymentStatus.Refunded))
            .Select(row => row.Payment)
            .GroupBy(payment => payment.Method)
            .Select(group => new PaymentMethodRow(group.Key, group.Count(), group.Sum(payment => payment.Amount)))
            .ToListAsync(cancellationToken);
        var byChannel = await paid
            .GroupBy(order => order.Channel)
            .Select(group => new ChannelRow(group.Key, group.Count(), group.Sum(order => order.Total)))
            .ToListAsync(cancellationToken);

        var discounts = summary is null
            ? new DiscountBreakdown(0m, 0m, 0m, 0m, 0m)
            : new DiscountBreakdown(summary.Tier, summary.Campaign, summary.Points, summary.Manual, summary.Tier + summary.Campaign + summary.Points + summary.Manual);

        return new FinancialReportResponse(
            period.ToResponse(),
            unitId,
            summary?.Orders ?? 0,
            summary?.Gross ?? 0m,
            summary?.Net ?? 0m,
            discounts,
            cancellations,
            refunds,
            byMethod.OrderBy(row => row.Method).ToList(),
            byChannel.OrderBy(row => row.Channel).ToList());
    }

    public async Task<UnitPerformanceResponse> GetUnitPerformanceAsync(Guid unitId, int? year, int? month, CancellationToken cancellationToken)
    {
        currentUser.EnsureUnitAccess(unitId);
        var unit = await db.Units.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == unitId, cancellationToken)
            ?? throw UnitService.UnitNotFound();
        var today = Clock.LocalDate(timeProvider.GetUtcNow(), options.Value.TimeZoneId);
        var targetYear = year ?? today.Year;
        var targetMonth = month ?? today.Month;
        UnitService.EnsureValidMonth(targetYear, targetMonth);
        var period = ReportPeriod.ForMonth(targetYear, targetMonth, options.Value);

        var goal = await db.UnitGoals.AsNoTracking().FirstOrDefaultAsync(
            candidate => candidate.UnitId == unitId && candidate.Year == targetYear && candidate.Month == targetMonth,
            cancellationToken);
        var paid = PaidOrders(period, unitId);
        var orders = await paid.CountAsync(cancellationToken);
        var revenue = orders == 0 ? 0m : await paid.SumAsync(order => order.Total, cancellationToken);

        var created = db.Orders.AsNoTracking().Where(order =>
            order.UnitId == unitId && order.CreatedAt >= period.StartUtc && order.CreatedAt < period.EndUtcExclusive);
        var createdCount = await created.CountAsync(cancellationToken);
        var cancelledCount = await created.CountAsync(order => order.Status == OrderStatus.Cancelled, cancellationToken);

        var readyEvents = await db.OrderStatusHistory
            .AsNoTracking()
            .Where(entry => entry.ToStatus == OrderStatus.Ready && entry.ChangedAt >= period.StartUtc && entry.ChangedAt < period.EndUtcExclusive)
            .Join(db.Orders.Where(order => order.UnitId == unitId && order.PaidAt != null), entry => entry.OrderId, order => order.Id, (entry, order) => new
            {
                entry.ChangedAt,
                PaidAt = order.PaidAt!.Value
            })
            .ToListAsync(cancellationToken);
        decimal? averagePreparation = readyEvents.Count == 0
            ? null
            : Math.Round((decimal)readyEvents.Average(entry => (entry.ChangedAt - entry.PaidAt).TotalMinutes), 1);

        return new UnitPerformanceResponse(
            unit.Id,
            unit.Name,
            targetYear,
            targetMonth,
            period.TimeZoneId,
            goal?.RevenueTarget,
            revenue,
            goal is { RevenueTarget: > 0 } ? Math.Round(revenue / goal.RevenueTarget * 100m, 1) : null,
            goal?.OrdersTarget,
            orders,
            goal is { OrdersTarget: > 0 } ? Math.Round(orders * 100m / goal.OrdersTarget, 1) : null,
            orders == 0 ? 0m : Money.Round(revenue / orders),
            createdCount,
            cancelledCount,
            createdCount == 0 ? 0m : Math.Round(cancelledCount * 100m / createdCount, 1),
            averagePreparation);
    }

    private ReportPeriod ResolvePeriod(DateOnly? from, DateOnly? to) =>
        ReportPeriod.Resolve(from, to, options.Value, timeProvider.GetUtcNow());

    private IQueryable<Order> PaidOrders(ReportPeriod period, Guid? unitId) =>
        db.Orders.AsNoTracking().Where(order =>
            order.PaidAt != null &&
            order.PaidAt >= period.StartUtc &&
            order.PaidAt < period.EndUtcExclusive &&
            order.Status != OrderStatus.Cancelled &&
            (unitId == null || order.UnitId == unitId));

    private static SalesReportRow Row(string key, string label, int orders, decimal gross, decimal discounts, decimal net) =>
        new(key, label, orders, gross, discounts, net, orders == 0 ? 0m : Money.Round(net / orders));

    private static string Escape(string value)
    {
        var sanitized = value.Length > 0 && "=+-@".Contains(value[0]) ? $"'{value}" : value;
        return sanitized.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? $"\"{sanitized.Replace("\"", "\"\"")}\"" : sanitized;
    }
}

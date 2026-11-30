using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Payments;
using RaizesDoNordeste.Domain.Units;

namespace RaizesDoNordeste.Application.Reports;

public enum ReportGrouping
{
    Unit,
    Region
}

public sealed record SalesReportQuery(DateOnly? From, DateOnly? To, ReportGrouping? GroupBy, Guid? UnitId);

public sealed record TopProductsQuery(DateOnly? From, DateOnly? To, Guid? UnitId, Region? Region, int? Top);

public sealed record FinancialReportQuery(DateOnly? From, DateOnly? To, Guid? UnitId);

public sealed record ReportPeriodResponse(DateOnly From, DateOnly To, string TimeZoneId);

public sealed record SalesReportResponse(
    ReportPeriodResponse Period,
    ReportGrouping GroupBy,
    IReadOnlyList<SalesReportRow> Rows,
    SalesReportRow Totals);

public sealed record SalesReportRow(
    string Key,
    string Label,
    int Orders,
    decimal GrossRevenue,
    decimal Discounts,
    decimal NetRevenue,
    decimal AverageTicket);

public sealed record TopProductsResponse(ReportPeriodResponse Period, IReadOnlyList<TopProductRow> Products);

public sealed record TopProductRow(int Rank, Guid ProductId, string ProductName, int QuantitySold, decimal Revenue, int Orders);

public sealed record FinancialReportResponse(
    ReportPeriodResponse Period,
    Guid? UnitId,
    int PaidOrders,
    decimal GrossRevenue,
    decimal NetRevenue,
    DiscountBreakdown Discounts,
    CancellationSummary Cancellations,
    RefundSummary Refunds,
    IReadOnlyList<PaymentMethodRow> ByPaymentMethod,
    IReadOnlyList<ChannelRow> ByChannel);

public sealed record DiscountBreakdown(decimal LoyaltyTier, decimal Campaign, decimal Points, decimal Manual, decimal Total);

public sealed record CancellationSummary(int Total, int AfterPayment, int PaymentTimeouts, decimal CancelledPaidAmount);

public sealed record RefundSummary(int Refunded, decimal RefundedAmount, int Pending, decimal PendingAmount);

public sealed record PaymentMethodRow(PaymentMethod Method, int Payments, decimal Amount);

public sealed record ChannelRow(OrderChannel Channel, int Orders, decimal NetRevenue);

public sealed record UnitPerformanceResponse(
    Guid UnitId,
    string UnitName,
    int Year,
    int Month,
    string TimeZoneId,
    decimal? RevenueTarget,
    decimal Revenue,
    decimal? RevenueAchievementPercent,
    int? OrdersTarget,
    int Orders,
    decimal? OrdersAchievementPercent,
    decimal AverageTicket,
    int CreatedOrders,
    int CancelledOrders,
    decimal CancellationRatePercent,
    decimal? AveragePreparationMinutes);

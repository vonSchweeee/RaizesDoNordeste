using System.Globalization;
using System.Text;
using RaizesDoNordeste.Api.Hosting;
using RaizesDoNordeste.Api.Security;
using RaizesDoNordeste.Application.Reports;
using RaizesDoNordeste.Domain.Units;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Api.Endpoints;

public static class ReportEndpoints
{
    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/reports").WithTags("Reports").RequireRoles(UserRole.Admin, UserRole.Manager);

        group.MapGet("/sales", async (DateOnly? from, DateOnly? to, string? groupBy, Guid? unitId, ReportService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetSalesAsync(SalesQuery(from, to, groupBy, unitId), cancellationToken)))
            .WithName("GetSalesReport")
            .WithSummary("Consolidated sales by unit or region")
            .WithDescription("from and to are dates (yyyy-MM-dd) in the headquarters time zone, to inclusive. Managers only see their own unit.")
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/sales/export", async (DateOnly? from, DateOnly? to, string? groupBy, Guid? unitId, ReportService service, TimeProvider timeProvider, CancellationToken cancellationToken) =>
            {
                var csv = await service.ExportSalesCsvAsync(SalesQuery(from, to, groupBy, unitId), cancellationToken);
                var fileName = $"sales-report-{timeProvider.GetUtcNow().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}.csv";
                return TypedResults.File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv; charset=utf-8", fileName);
            })
            .WithName("ExportSalesReport")
            .WithSummary("Export the sales report as CSV")
            .WithDescription("Same filters as the sales report. Returns a UTF-8 CSV file with CRLF line endings and a header row.")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv")
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/top-products", async (DateOnly? from, DateOnly? to, Guid? unitId, string? region, int? top, ReportService service, CancellationToken cancellationToken) =>
            {
                var query = new TopProductsQuery(from, to, unitId, QueryValues.ParseEnum<Region>(region, "region"), top);
                return TypedResults.Ok(await service.GetTopProductsAsync(query, cancellationToken));
            })
            .WithName("GetTopProducts")
            .WithSummary("Best-selling products")
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/financial", async (DateOnly? from, DateOnly? to, Guid? unitId, ReportService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetFinancialAsync(new FinancialReportQuery(from, to, unitId), cancellationToken)))
            .WithName("GetFinancialReport")
            .WithSummary("Gross and net revenue, discounts, cancellations, refunds, payment methods and channels")
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/units/{unitId:guid}/performance", async (Guid unitId, int? year, int? month, ReportService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetUnitPerformanceAsync(unitId, year, month, cancellationToken)))
            .WithName("GetUnitPerformance")
            .WithSummary("Goal versus actual KPIs of a unit for a month")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return routes;
    }

    private static SalesReportQuery SalesQuery(DateOnly? from, DateOnly? to, string? groupBy, Guid? unitId) =>
        new(from, to, QueryValues.ParseEnum<ReportGrouping>(groupBy, "groupBy"), unitId);
}

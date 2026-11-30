using RaizesDoNordeste.Api.ErrorHandling;
using RaizesDoNordeste.Api.Hosting;
using RaizesDoNordeste.Api.Security;
using RaizesDoNordeste.Application.Inventory;
using RaizesDoNordeste.Domain.Inventory;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Api.Endpoints;

public static class InventoryEndpoints
{
    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/units/{unitId:guid}/inventory").WithTags("Inventory");

        group.MapGet("/", async (Guid unitId, bool? lowStockOnly, InventoryService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ListAsync(unitId, lowStockOnly ?? false, cancellationToken)))
            .RequireRoles(UserRole.Admin, UserRole.Manager, UserRole.Attendant)
            .WithName("ListInventory")
            .WithSummary("List the stock of a unit")
            .WithDescription("Stock is controlled per unit. lowStockOnly=true returns items at or below their minimum quantity.")
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/movements", async (Guid unitId, RegisterStockMovementRequest request, InventoryService service, CancellationToken cancellationToken) =>
            {
                var registered = await service.RegisterMovementAsync(unitId, request, cancellationToken);
                return TypedResults.Created($"/api/v1/units/{unitId}/inventory/movements", registered);
            })
            .Validate<RegisterStockMovementRequest>()
            .RequireRoles(UserRole.Admin, UserRole.Manager)
            .WithName("RegisterStockMovement")
            .WithSummary("Register a stock entry, loss or adjustment")
            .WithDescription("Every manual movement requires a reason and is audited. Losses cannot make the stock negative.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/movements", async (Guid unitId, Guid? productId, string? type, DateTimeOffset? from, DateTimeOffset? to, int? page, int? pageSize, InventoryService service, CancellationToken cancellationToken) =>
            {
                var query = new StockMovementQuery(productId, QueryValues.ParseEnum<InventoryMovementType>(type, "type"), from, to, page, pageSize);
                return TypedResults.Ok(await service.ListMovementsAsync(unitId, query, cancellationToken));
            })
            .RequireRoles(UserRole.Admin, UserRole.Manager)
            .WithName("ListStockMovements")
            .WithSummary("List the stock movement history of a unit")
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return routes;
    }
}

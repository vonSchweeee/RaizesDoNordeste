using RaizesDoNordeste.Api.ErrorHandling;
using RaizesDoNordeste.Api.Security;
using RaizesDoNordeste.Application.Menu;
using RaizesDoNordeste.Application.Units;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Api.Endpoints;

public static class UnitEndpoints
{
    public static IEndpointRouteBuilder MapUnitEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/units").WithTags("Units");

        group.MapGet("/", async (bool? includeInactive, UnitService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ListAsync(includeInactive ?? false, cancellationToken)))
            .AllowAnonymous()
            .WithName("ListUnits")
            .WithSummary("List units")
            .WithDescription("Lists active units with their opening hours, accepted channels and whether they are open now. Inactive units are included only for administrators that pass includeInactive=true.");

        group.MapGet("/{unitId:guid}", async (Guid unitId, UnitService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAsync(unitId, cancellationToken)))
            .AllowAnonymous()
            .WithName("GetUnit")
            .WithSummary("Get a unit")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", async (CreateUnitRequest request, UnitService service, CancellationToken cancellationToken) =>
            {
                var unit = await service.CreateAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/units/{unit.Id}", unit);
            })
            .Validate<CreateUnitRequest>()
            .RequireRoles(UserRole.Admin)
            .WithName("CreateUnit")
            .WithSummary("Create a unit")
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{unitId:guid}", async (Guid unitId, UpdateUnitRequest request, UnitService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.UpdateAsync(unitId, request, cancellationToken)))
            .Validate<UpdateUnitRequest>()
            .RequireRoles(UserRole.Admin)
            .WithName("UpdateUnit")
            .WithSummary("Update a unit")
            .WithDescription("Updates the unit's operating rules (hours, time zone, kitchen type, accepted channels) or deactivates it. The menu cache of the unit is invalidated.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{unitId:guid}/goals/{year:int}/{month:int}", async (Guid unitId, int year, int month, SetUnitGoalRequest request, UnitService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.SetGoalAsync(unitId, year, month, request, cancellationToken)))
            .Validate<SetUnitGoalRequest>()
            .RequireRoles(UserRole.Admin)
            .WithName("SetUnitGoal")
            .WithSummary("Set the monthly revenue and order goals of a unit")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{unitId:guid}/goals", async (Guid unitId, int? year, UnitService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ListGoalsAsync(unitId, year, cancellationToken)))
            .RequireRoles(UserRole.Admin, UserRole.Manager)
            .WithName("ListUnitGoals")
            .WithSummary("List the goals of a unit")
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/{unitId:guid}/menu", async (Guid unitId, MenuService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetMenuAsync(unitId, cancellationToken)))
            .AllowAnonymous()
            .WithTags("Catalog")
            .WithName("GetUnitMenu")
            .WithSummary("Get the menu of a unit")
            .WithDescription("Returns only active, available, in-season products the unit's kitchen can prepare, with the unit's effective price and regional notes. Cached for a short period and invalidated on changes.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return routes;
    }
}

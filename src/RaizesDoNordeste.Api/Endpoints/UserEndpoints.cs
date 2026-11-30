using RaizesDoNordeste.Api.ErrorHandling;
using RaizesDoNordeste.Api.Hosting;
using RaizesDoNordeste.Api.Security;
using RaizesDoNordeste.Application.Users;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Api.Endpoints;

public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/users").WithTags("Staff").RequireRoles(UserRole.Admin, UserRole.Manager);

        group.MapPost("/", async (CreateStaffUserRequest request, UserService service, CancellationToken cancellationToken) =>
            {
                var user = await service.CreateStaffAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/users/{user.Id}", user);
            })
            .Validate<CreateStaffUserRequest>()
            .WithName("CreateStaffUser")
            .WithSummary("Create a staff user")
            .WithDescription("Administrators create any staff role; managers create attendants, kitchen and kiosk users of their own unit.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/", async (Guid? unitId, string? role, bool? isActive, int? page, int? pageSize, UserService service, CancellationToken cancellationToken) =>
            {
                var query = new StaffQuery(unitId, QueryValues.ParseEnum<UserRole>(role, "role"), isActive, page, pageSize);
                return TypedResults.Ok(await service.ListStaffAsync(query, cancellationToken));
            })
            .WithName("ListStaffUsers")
            .WithSummary("List staff users");

        group.MapPatch("/{userId:guid}/status", async (Guid userId, SetUserStatusRequest request, UserService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.SetStatusAsync(userId, request, cancellationToken)))
            .Validate<SetUserStatusRequest>()
            .WithName("SetStaffUserStatus")
            .WithSummary("Activate or deactivate a staff user")
            .WithDescription("Deactivated users cannot log in and their tokens stop being accepted. The change is audited.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return routes;
    }
}

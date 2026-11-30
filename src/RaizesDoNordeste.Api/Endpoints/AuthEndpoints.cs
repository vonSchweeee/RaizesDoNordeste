using RaizesDoNordeste.Api.ErrorHandling;
using RaizesDoNordeste.Api.Hosting;
using RaizesDoNordeste.Api.Security;
using RaizesDoNordeste.Application.Auth;

namespace RaizesDoNordeste.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/auth").WithTags("Auth");

        group.MapPost("/register", async (RegisterCustomerRequest request, AuthService service, CancellationToken cancellationToken) =>
                TypedResults.Created("/api/v1/auth/me", await service.RegisterAsync(request, cancellationToken)))
            .Validate<RegisterCustomerRequest>()
            .AllowAnonymous()
            .WithName("RegisterCustomer")
            .WithSummary("Register a customer account")
            .WithDescription("Creates a customer with the mandatory terms consent and optional loyalty and marketing consents (LGPD). A loyalty account is opened for every customer.")
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/login", async (LoginRequest request, AuthService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.LoginAsync(request, cancellationToken)))
            .Validate<LoginRequest>()
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingSetup.LoginPolicy)
            .WithName("Login")
            .WithSummary("Authenticate and obtain a JWT access token")
            .WithDescription("Returns a bearer token valid for the configured lifetime. Failed attempts are audited without storing the e-mail address.")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapGet("/me", async (AuthService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetCurrentUserAsync(cancellationToken)))
            .RequireAuthenticatedUser()
            .WithName("GetCurrentUser")
            .WithSummary("Get the authenticated user")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return routes;
    }
}

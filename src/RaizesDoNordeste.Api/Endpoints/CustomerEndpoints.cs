using RaizesDoNordeste.Api.ErrorHandling;
using RaizesDoNordeste.Api.Security;
using RaizesDoNordeste.Application.Customers;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Api.Endpoints;

public static class CustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/customers").WithTags("Customers and privacy");

        group.MapGet("/me", async (CustomerService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetMyProfileAsync(cancellationToken)))
            .RequireRoles(UserRole.Customer)
            .WithName("GetMyProfile")
            .WithSummary("Get the caller's profile");

        group.MapPut("/me", async (UpdateCustomerProfileRequest request, CustomerService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.UpdateMyProfileAsync(request, cancellationToken)))
            .Validate<UpdateCustomerProfileRequest>()
            .RequireRoles(UserRole.Customer)
            .WithName("UpdateMyProfile")
            .WithSummary("Correct the caller's personal data");

        group.MapGet("/me/consents", async (CustomerService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetMyConsentsAsync(cancellationToken)))
            .RequireRoles(UserRole.Customer)
            .WithName("GetMyConsents")
            .WithSummary("Get the caller's current consents and consent history");

        group.MapPost("/me/consents", async (ChangeConsentRequest request, CustomerService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ChangeMyConsentAsync(request, cancellationToken)))
            .Validate<ChangeConsentRequest>()
            .RequireRoles(UserRole.Customer)
            .WithName("ChangeMyConsent")
            .WithSummary("Grant or revoke a consent purpose")
            .WithDescription("LOYALTY and MARKETING can be granted or revoked at any time; the history is append-only. TERMS cannot be revoked (delete the account instead).")
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/me/data-export", async (CustomerService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ExportMyDataAsync(cancellationToken)))
            .RequireRoles(UserRole.Customer)
            .WithName("ExportMyData")
            .WithSummary("Export the caller's personal data (LGPD portability)")
            .WithDescription("The export is audited.");

        group.MapDelete("/me", async (CustomerService service, CancellationToken cancellationToken) =>
            {
                await service.DeleteMyAccountAsync(cancellationToken);
                return TypedResults.NoContent();
            })
            .RequireRoles(UserRole.Customer)
            .WithName("DeleteMyAccount")
            .WithSummary("Delete the caller's account")
            .WithDescription("Personal data is anonymized; orders are kept without personal data for fiscal and statistical purposes.");

        group.MapGet("/{customerId:guid}", async (Guid customerId, string? reason, CustomerService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetCustomerForAdminAsync(customerId, reason, cancellationToken)))
            .RequireRoles(UserRole.Admin)
            .WithName("GetCustomerForAdmin")
            .WithSummary("Access a customer's personal data with a justification")
            .WithDescription("The reason query parameter is mandatory and the access is audited.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{customerId:guid}/anonymize", async (Guid customerId, AnonymizeCustomerRequest request, CustomerService service, CancellationToken cancellationToken) =>
            {
                await service.AnonymizeByAdminAsync(customerId, request, cancellationToken);
                return TypedResults.NoContent();
            })
            .Validate<AnonymizeCustomerRequest>()
            .RequireRoles(UserRole.Admin)
            .WithName("AnonymizeCustomer")
            .WithSummary("Anonymize a customer on request")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return routes;
    }
}

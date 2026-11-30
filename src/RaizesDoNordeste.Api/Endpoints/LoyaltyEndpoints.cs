using RaizesDoNordeste.Api.ErrorHandling;
using RaizesDoNordeste.Api.Security;
using RaizesDoNordeste.Application.Campaigns;
using RaizesDoNordeste.Application.Loyalty;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Api.Endpoints;

public static class LoyaltyEndpoints
{
    public static IEndpointRouteBuilder MapLoyaltyEndpoints(this IEndpointRouteBuilder routes)
    {
        var loyalty = routes.MapGroup("/loyalty").WithTags("Loyalty");

        loyalty.MapGet("/me", async (LoyaltyService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetMyAccountAsync(cancellationToken)))
            .RequireRoles(UserRole.Customer)
            .WithName("GetMyLoyaltyAccount")
            .WithSummary("Get the caller's points balance, tier and ledger")
            .WithDescription("Requires the loyalty consent (LGPD).")
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        loyalty.MapGet("/me/campaigns", async (LoyaltyService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetMyEligibleCampaignsAsync(cancellationToken)))
            .RequireRoles(UserRole.Customer)
            .WithName("GetMyEligibleCampaigns")
            .WithSummary("List the active campaigns the caller is eligible for")
            .WithDescription("Requires the marketing consent (LGPD).")
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        var campaigns = routes.MapGroup("/campaigns").WithTags("Campaigns");

        campaigns.MapPost("/", async (CreateCampaignRequest request, CampaignService service, CancellationToken cancellationToken) =>
            {
                var campaign = await service.CreateAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/campaigns/{campaign.Id}", campaign);
            })
            .Validate<CreateCampaignRequest>()
            .RequireRoles(UserRole.Admin)
            .WithName("CreateCampaign")
            .WithSummary("Create a segmented campaign")
            .WithDescription("Segments by age range, order frequency, loyalty tier and region. Only customers with marketing consent are targeted.");

        campaigns.MapGet("/", async (bool? activeOnly, int? page, int? pageSize, CampaignService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ListAsync(new CampaignQuery(activeOnly, page, pageSize), cancellationToken)))
            .RequireRoles(UserRole.Admin)
            .WithName("ListCampaigns")
            .WithSummary("List campaigns");

        campaigns.MapGet("/{campaignId:guid}/audience", async (Guid campaignId, CampaignService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAudienceAsync(campaignId, cancellationToken)))
            .RequireRoles(UserRole.Admin)
            .WithName("GetCampaignAudience")
            .WithSummary("Get anonymized audience figures of a campaign")
            .WithDescription("Aggregated counts by age bracket and tier; buckets smaller than the configured minimum are suppressed.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return routes;
    }
}

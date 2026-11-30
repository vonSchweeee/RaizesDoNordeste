using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Units;

namespace RaizesDoNordeste.Application.Campaigns;

public sealed record CreateCampaignRequest(
    string Name,
    string? Description,
    decimal? DiscountPercent,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    int? MinAge,
    int? MaxAge,
    int? MinOrdersInWindow,
    LoyaltyTier? RequiredTier,
    Region? Region);

public sealed record CampaignQuery(bool? ActiveOnly, int? Page, int? PageSize)
{
    public PagedRequest Paging => new(Page, PageSize);
}

public sealed record CampaignResponse(
    Guid Id,
    string Name,
    string Description,
    decimal DiscountPercent,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int? MinAge,
    int? MaxAge,
    int? MinOrdersInWindow,
    LoyaltyTier? RequiredTier,
    Region? Region,
    bool IsActive);

public sealed record CampaignAudienceResponse(
    Guid CampaignId,
    DateTimeOffset CalculatedAt,
    int ConsentingCustomers,
    int EligibleCustomers,
    int MinimumBucketSize,
    IReadOnlyList<AudienceBucketResponse> ByAgeBracket,
    IReadOnlyList<AudienceBucketResponse> ByTier);

public sealed record AudienceBucketResponse(string Bucket, int? Count, bool Suppressed);

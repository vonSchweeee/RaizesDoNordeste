using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Loyalty;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Campaigns;

public sealed class CampaignService(
    IAppDbContext db,
    AuditTrail auditTrail,
    CustomerSegments customerSegments,
    IOptions<PrivacyOptions> privacyOptions,
    TimeProvider timeProvider)
{
    private static readonly (string Bucket, int Min, int Max)[] AgeBrackets =
    [
        ("UNDER_18", 0, 17),
        ("18_24", 18, 24),
        ("25_34", 25, 34),
        ("35_44", 35, 44),
        ("45_59", 45, 59),
        ("60_PLUS", 60, int.MaxValue)
    ];

    public async Task<CampaignResponse> CreateAsync(CreateCampaignRequest request, CancellationToken cancellationToken)
    {
        var campaign = new Campaign(
            request.Name.Trim(),
            request.Description?.Trim() ?? string.Empty,
            request.DiscountPercent!.Value,
            request.StartsAt!.Value,
            request.EndsAt!.Value,
            request.MinAge,
            request.MaxAge,
            request.MinOrdersInWindow,
            request.RequiredTier,
            request.Region,
            timeProvider.GetUtcNow());
        db.Campaigns.Add(campaign);
        auditTrail.Record(
            AuditAction.CampaignCreated,
            nameof(Campaign),
            campaign.Id.ToString(),
            details: new
            {
                campaign.Name,
                campaign.DiscountPercent,
                campaign.StartsAt,
                campaign.EndsAt,
                campaign.MinAge,
                campaign.MaxAge,
                campaign.MinOrdersInWindow,
                campaign.RequiredTier,
                campaign.Region
            });
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(campaign);
    }

    public async Task<PagedResponse<CampaignResponse>> ListAsync(CampaignQuery query, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var campaigns = db.Campaigns.AsNoTracking();
        if (query.ActiveOnly == true)
        {
            campaigns = campaigns.Where(campaign => campaign.IsActive && campaign.StartsAt <= now && campaign.EndsAt > now);
        }

        var page = await campaigns.OrderByDescending(campaign => campaign.StartsAt).ToPagedResponseAsync(query.Paging, cancellationToken);
        return new PagedResponse<CampaignResponse>(page.Items.Select(ToResponse).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<CampaignAudienceResponse> GetAudienceAsync(Guid campaignId, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == campaignId, cancellationToken)
            ?? throw DomainException.NotFound(ErrorCodes.CampaignNotFound, "Campaign not found.");
        var now = timeProvider.GetUtcNow();
        var evaluationInstant = campaign.IsRunningAt(now) ? now : campaign.StartsAt;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var candidates = await db.Users
            .AsNoTracking()
            .Where(user => user.Role == UserRole.Customer && user.IsActive && user.AnonymizedAt == null && user.HasMarketingConsent)
            .Select(user => new { user.Id, user.BirthDate })
            .ToListAsync(cancellationToken);
        var paidOrders = await customerSegments.PaidOrdersInWindowByCustomerAsync(now, cancellationToken);

        var eligible = candidates
            .Select(candidate =>
            {
                int? age = candidate.BirthDate.HasValue ? AgeCalculator.AgeOn(candidate.BirthDate.Value, today) : null;
                var profile = new CustomerSegmentProfile(age, paidOrders.GetValueOrDefault(candidate.Id), true);
                return new { Age = age, profile.Tier, Eligible = campaign.IsEligible(profile, evaluationInstant) };
            })
            .Where(candidate => candidate.Eligible)
            .ToList();

        var minimumBucket = Math.Max(1, privacyOptions.Value.AudienceMinimumBucketSize);
        var byAge = AgeBrackets
            .Select(bracket => Bucket(bracket.Bucket, eligible.Count(candidate => candidate.Age >= bracket.Min && candidate.Age <= bracket.Max), minimumBucket))
            .Append(Bucket("UNKNOWN", eligible.Count(candidate => candidate.Age is null), minimumBucket))
            .ToList();
        var byTier = Enum.GetValues<LoyaltyTier>()
            .Select(tier => Bucket(tier.ToUpperSnakeCase(), eligible.Count(candidate => candidate.Tier == tier), minimumBucket))
            .ToList();

        return new CampaignAudienceResponse(campaign.Id, now, candidates.Count, eligible.Count, minimumBucket, byAge, byTier);
    }

    public static CampaignResponse ToResponse(Campaign campaign) => new(
        campaign.Id,
        campaign.Name,
        campaign.Description,
        campaign.DiscountPercent,
        campaign.StartsAt,
        campaign.EndsAt,
        campaign.MinAge,
        campaign.MaxAge,
        campaign.MinOrdersInWindow,
        campaign.RequiredTier,
        campaign.Region,
        campaign.IsActive);

    private static AudienceBucketResponse Bucket(string bucket, int count, int minimumBucket) =>
        count > 0 && count < minimumBucket
            ? new AudienceBucketResponse(bucket, null, true)
            : new AudienceBucketResponse(bucket, count, false);
}

using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Units;

namespace RaizesDoNordeste.Domain.Loyalty;

public sealed class Campaign
{
    public const decimal MaximumDiscountPercent = 50m;

    private Campaign()
    {
    }

    public Campaign(
        string name,
        string description,
        decimal discountPercent,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        int? minAge,
        int? maxAge,
        int? minOrdersInWindow,
        LoyaltyTier? requiredTier,
        Region? region,
        DateTimeOffset now,
        Guid? id = null)
    {
        if (endsAt <= startsAt)
        {
            throw DomainException.Validation(ErrorCodes.ValidationFailed, "Campaign end must be after its start.");
        }

        if (minAge.HasValue && maxAge.HasValue && minAge > maxAge)
        {
            throw DomainException.Validation(ErrorCodes.ValidationFailed, "Minimum age cannot be greater than maximum age.");
        }

        Id = id ?? EntityId.New();
        Name = name;
        Description = description;
        DiscountPercent = discountPercent;
        StartsAt = startsAt.ToUniversalTime();
        EndsAt = endsAt.ToUniversalTime();
        MinAge = minAge;
        MaxAge = maxAge;
        MinOrdersInWindow = minOrdersInWindow;
        RequiredTier = requiredTier;
        Region = region;
        IsActive = true;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public decimal DiscountPercent { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public int? MinAge { get; private set; }

    public int? MaxAge { get; private set; }

    public int? MinOrdersInWindow { get; private set; }

    public LoyaltyTier? RequiredTier { get; private set; }

    public Region? Region { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool HasAgeCriteria => MinAge.HasValue || MaxAge.HasValue;

    public bool IsRunningAt(DateTimeOffset instant) => IsActive && instant >= StartsAt && instant < EndsAt;

    public bool IsEligible(CustomerSegmentProfile profile, DateTimeOffset now)
    {
        if (!IsRunningAt(now) || !profile.HasMarketingConsent)
        {
            return false;
        }

        if (HasAgeCriteria)
        {
            if (profile.Age is null)
            {
                return false;
            }

            if ((MinAge.HasValue && profile.Age < MinAge) || (MaxAge.HasValue && profile.Age > MaxAge))
            {
                return false;
            }
        }

        if (MinOrdersInWindow.HasValue && profile.PaidOrdersInWindow < MinOrdersInWindow)
        {
            return false;
        }

        return RequiredTier is null || profile.Tier >= RequiredTier;
    }

    public bool AppliesToRegion(Region unitRegion) => Region is null || Region == unitRegion;

    public void Deactivate() => IsActive = false;
}

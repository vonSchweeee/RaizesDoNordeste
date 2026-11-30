namespace RaizesDoNordeste.Domain.Loyalty;

public sealed record CustomerSegmentProfile(int? Age, int PaidOrdersInWindow, bool HasMarketingConsent)
{
    public LoyaltyTier Tier => LoyaltyPolicy.TierFor(PaidOrdersInWindow);
}

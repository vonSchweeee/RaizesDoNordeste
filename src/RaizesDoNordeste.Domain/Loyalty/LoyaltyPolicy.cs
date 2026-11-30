using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Loyalty;

public static class LoyaltyPolicy
{
    public const int WelcomeBonusPoints = 100;
    public const int MinimumRedemptionPoints = 100;
    public const decimal PointValue = 0.05m;
    public const int FrequencyWindowDays = 90;
    public const int SilverMinimumOrders = 5;
    public const int GoldMinimumOrders = 15;

    public static int PointsEarnedFor(decimal paidAmount) => paidAmount <= 0 ? 0 : (int)Math.Floor(paidAmount);

    public static decimal RedemptionValue(int points) => Money.Round(points * PointValue);

    public static LoyaltyTier TierFor(int paidOrdersInWindow) => paidOrdersInWindow switch
    {
        >= GoldMinimumOrders => LoyaltyTier.Gold,
        >= SilverMinimumOrders => LoyaltyTier.Silver,
        _ => LoyaltyTier.Bronze
    };

    public static int MinimumOrdersFor(LoyaltyTier tier) => tier switch
    {
        LoyaltyTier.Gold => GoldMinimumOrders,
        LoyaltyTier.Silver => SilverMinimumOrders,
        _ => 0
    };

    public static decimal DiscountPercentFor(LoyaltyTier tier) => tier switch
    {
        LoyaltyTier.Gold => 10m,
        LoyaltyTier.Silver => 5m,
        _ => 0m
    };

    public static DateTimeOffset FrequencyWindowStart(DateTimeOffset now) => now.AddDays(-FrequencyWindowDays);

    public static void EnsureRedeemable(int requestedPoints, int balance)
    {
        if (requestedPoints < MinimumRedemptionPoints)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.MinimumRedemptionNotReached,
                $"The minimum redemption is {MinimumRedemptionPoints} points.");
        }

        if (requestedPoints > balance)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.InsufficientPoints,
                $"Requested {requestedPoints} points but the balance is {balance}.",
                new Dictionary<string, object?> { ["balance"] = balance, ["requested"] = requestedPoints });
        }
    }
}

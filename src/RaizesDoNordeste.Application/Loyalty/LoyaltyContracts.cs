using RaizesDoNordeste.Domain.Loyalty;

namespace RaizesDoNordeste.Application.Loyalty;

public sealed record LoyaltyAccountResponse(
    Guid CustomerId,
    int PointsBalance,
    decimal PointsValue,
    int MinimumRedemptionPoints,
    decimal PointValue,
    LoyaltyTier Tier,
    decimal TierDiscountPercent,
    int PaidOrdersInWindow,
    int FrequencyWindowDays,
    LoyaltyTier? NextTier,
    int? OrdersToNextTier,
    IReadOnlyList<LoyaltyTransactionResponse> RecentTransactions);

public sealed record LoyaltyTransactionResponse(Guid Id, LoyaltyTransactionType Type, int Points, Guid? OrderId, DateTimeOffset OccurredAt);

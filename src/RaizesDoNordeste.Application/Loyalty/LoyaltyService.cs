using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Campaigns;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Loyalty;

public sealed class LoyaltyService(
    IAppDbContext db,
    ICurrentUser currentUser,
    LoyaltyLedger loyaltyLedger,
    CustomerSegments customerSegments,
    TimeProvider timeProvider)
{
    private const int RecentTransactionsLimit = 50;

    public async Task<LoyaltyAccountResponse> GetMyAccountAsync(CancellationToken cancellationToken)
    {
        var customer = await LoadCustomerAsync(cancellationToken);
        if (!customer.HasLoyaltyConsent)
        {
            throw DomainException.BusinessRule(ErrorCodes.LoyaltyConsentRequired, "Grant the loyalty program consent to join the program.");
        }

        var now = timeProvider.GetUtcNow();
        var paidOrders = await customerSegments.PaidOrdersInWindowAsync(customer.Id, now, cancellationToken);
        var tier = LoyaltyPolicy.TierFor(paidOrders);
        LoyaltyTier? nextTier = tier switch
        {
            LoyaltyTier.Bronze => LoyaltyTier.Silver,
            LoyaltyTier.Silver => LoyaltyTier.Gold,
            _ => null
        };
        var balance = await loyaltyLedger.BalanceAsync(customer.Id, cancellationToken);
        var transactions = await db.LoyaltyTransactions
            .AsNoTracking()
            .Where(transaction => transaction.CustomerId == customer.Id)
            .OrderByDescending(transaction => transaction.OccurredAt)
            .ThenByDescending(transaction => transaction.Id)
            .Take(RecentTransactionsLimit)
            .Select(transaction => new LoyaltyTransactionResponse(
                transaction.Id,
                transaction.Type,
                transaction.Points,
                transaction.OrderId,
                transaction.OccurredAt))
            .ToListAsync(cancellationToken);

        return new LoyaltyAccountResponse(
            customer.Id,
            balance,
            LoyaltyPolicy.RedemptionValue(balance),
            LoyaltyPolicy.MinimumRedemptionPoints,
            LoyaltyPolicy.PointValue,
            tier,
            LoyaltyPolicy.DiscountPercentFor(tier),
            paidOrders,
            LoyaltyPolicy.FrequencyWindowDays,
            nextTier,
            nextTier.HasValue ? LoyaltyPolicy.MinimumOrdersFor(nextTier.Value) - paidOrders : null,
            transactions);
    }

    public async Task<IReadOnlyList<CampaignResponse>> GetMyEligibleCampaignsAsync(CancellationToken cancellationToken)
    {
        var customer = await LoadCustomerAsync(cancellationToken);
        if (!customer.HasMarketingConsent)
        {
            throw DomainException.BusinessRule(ErrorCodes.MarketingConsentRequired, "Grant the marketing consent to see campaigns.");
        }

        var now = timeProvider.GetUtcNow();
        var profile = await customerSegments.ProfileAsync(customer, now, cancellationToken);
        var campaigns = await db.Campaigns
            .AsNoTracking()
            .Where(campaign => campaign.IsActive && campaign.StartsAt <= now && campaign.EndsAt > now)
            .OrderByDescending(campaign => campaign.DiscountPercent)
            .ToListAsync(cancellationToken);
        return campaigns
            .Where(campaign => campaign.IsEligible(profile, now))
            .Select(CampaignService.ToResponse)
            .ToList();
    }

    private async Task<User> LoadCustomerAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        return await db.Users.AsNoTracking().FirstOrDefaultAsync(
                user => user.Id == userId && user.Role == UserRole.Customer,
                cancellationToken)
            ?? throw DomainException.NotFound(ErrorCodes.CustomerNotFound, "Customer not found.");
    }
}

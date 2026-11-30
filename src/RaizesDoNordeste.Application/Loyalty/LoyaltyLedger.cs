using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Domain.Loyalty;

namespace RaizesDoNordeste.Application.Loyalty;

public sealed class LoyaltyLedger(IAppDbContext db)
{
    private const int MaximumAttempts = 5;

    public async Task CreditAsync(
        Guid customerId,
        Guid? orderId,
        LoyaltyTransactionType type,
        int points,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (points <= 0)
        {
            return;
        }

        var affected = await db.LoyaltyAccounts
            .Where(account => account.CustomerId == customerId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.PointsBalance, account => account.PointsBalance + points)
                    .SetProperty(account => account.UpdatedAt, now),
                cancellationToken);

        if (affected == 0)
        {
            db.LoyaltyAccounts.Add(new LoyaltyAccount(customerId, now));
            await db.SaveChangesAsync(cancellationToken);
            await CreditAsync(customerId, orderId, type, points, now, cancellationToken);
            return;
        }

        db.LoyaltyTransactions.Add(new LoyaltyTransaction(customerId, orderId, type, points, now));
    }

    public async Task<bool> TryDebitAsync(
        Guid customerId,
        Guid? orderId,
        LoyaltyTransactionType type,
        int points,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (points <= 0)
        {
            return true;
        }

        var affected = await db.LoyaltyAccounts
            .Where(account => account.CustomerId == customerId && account.PointsBalance >= points)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.PointsBalance, account => account.PointsBalance - points)
                    .SetProperty(account => account.UpdatedAt, now),
                cancellationToken);

        if (affected == 0)
        {
            return false;
        }

        db.LoyaltyTransactions.Add(new LoyaltyTransaction(customerId, orderId, type, -points, now));
        return true;
    }

    public async Task<int> DebitUpToAsync(
        Guid customerId,
        Guid? orderId,
        LoyaltyTransactionType type,
        int points,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaximumAttempts; attempt++)
        {
            var balance = await BalanceAsync(customerId, cancellationToken);
            var amount = Math.Min(points, balance);
            if (amount <= 0)
            {
                return 0;
            }

            if (await TryDebitAsync(customerId, orderId, type, amount, now, cancellationToken))
            {
                return amount;
            }
        }

        return 0;
    }

    public async Task<bool> TryGrantWelcomeBonusAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var affected = await db.LoyaltyAccounts
            .Where(account => account.CustomerId == customerId && !account.WelcomeBonusGranted)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.WelcomeBonusGranted, true)
                    .SetProperty(account => account.PointsBalance, account => account.PointsBalance + LoyaltyPolicy.WelcomeBonusPoints)
                    .SetProperty(account => account.UpdatedAt, now),
                cancellationToken);

        if (affected == 0)
        {
            return false;
        }

        db.LoyaltyTransactions.Add(new LoyaltyTransaction(
            customerId,
            null,
            LoyaltyTransactionType.WelcomeBonus,
            LoyaltyPolicy.WelcomeBonusPoints,
            now));
        return true;
    }

    public async Task<int> BalanceAsync(Guid customerId, CancellationToken cancellationToken) =>
        await db.LoyaltyAccounts
            .Where(account => account.CustomerId == customerId)
            .Select(account => (int?)account.PointsBalance)
            .FirstOrDefaultAsync(cancellationToken) ?? 0;
}

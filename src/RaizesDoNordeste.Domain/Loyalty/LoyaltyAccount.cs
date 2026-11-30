namespace RaizesDoNordeste.Domain.Loyalty;

public sealed class LoyaltyAccount
{
    private LoyaltyAccount()
    {
    }

    public LoyaltyAccount(Guid customerId, DateTimeOffset now)
    {
        CustomerId = customerId;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid CustomerId { get; private set; }

    public int PointsBalance { get; private set; }

    public bool WelcomeBonusGranted { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public LoyaltyTransaction? GrantWelcomeBonus(DateTimeOffset now)
    {
        if (WelcomeBonusGranted)
        {
            return null;
        }

        WelcomeBonusGranted = true;
        PointsBalance += LoyaltyPolicy.WelcomeBonusPoints;
        UpdatedAt = now;
        return new LoyaltyTransaction(CustomerId, null, LoyaltyTransactionType.WelcomeBonus, LoyaltyPolicy.WelcomeBonusPoints, now);
    }
}

using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Loyalty;

public sealed class LoyaltyTransaction
{
    private LoyaltyTransaction()
    {
    }

    public LoyaltyTransaction(Guid customerId, Guid? orderId, LoyaltyTransactionType type, int points, DateTimeOffset occurredAt)
    {
        Id = EntityId.New();
        CustomerId = customerId;
        OrderId = orderId;
        Type = type;
        Points = points;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; private set; }

    public Guid CustomerId { get; private set; }

    public Guid? OrderId { get; private set; }

    public LoyaltyTransactionType Type { get; private set; }

    public int Points { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }
}

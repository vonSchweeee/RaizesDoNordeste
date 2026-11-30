namespace RaizesDoNordeste.Domain.Payments;

public enum PaymentStatus
{
    Pending,
    Approved,
    Declined,
    Failed,
    RefundPending,
    Refunded
}

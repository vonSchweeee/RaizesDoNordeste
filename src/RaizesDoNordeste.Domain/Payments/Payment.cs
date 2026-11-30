using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Payments;

public sealed class Payment
{
    public const string NotProcessedByProviderReason = "NOT_PROCESSED_BY_PROVIDER";

    public const string ProviderRejectedReason = "PROVIDER_REJECTED";

    public const string AmountMismatchReason = "AMOUNT_MISMATCH";

    public static readonly PaymentStatus[] ActiveStatuses = [PaymentStatus.Pending, PaymentStatus.Failed, PaymentStatus.Approved];

    private Payment()
    {
    }

    public Payment(Guid orderId, PaymentMethod method, decimal amount, string idempotencyKey, DateTimeOffset now)
    {
        Id = EntityId.New();
        OrderId = orderId;
        Method = method;
        Amount = Money.Round(amount);
        IdempotencyKey = idempotencyKey;
        Status = PaymentStatus.Pending;
        RequestedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public PaymentMethod Method { get; private set; }

    public PaymentStatus Status { get; private set; }

    public decimal Amount { get; private set; }

    public string IdempotencyKey { get; private set; } = string.Empty;

    public string? GatewayPaymentId { get; private set; }

    public string? FailureReason { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset? RefundedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public uint Version { get; private set; }

    public bool IsAwaitingResult => Status is PaymentStatus.Pending or PaymentStatus.Failed;

    public bool BlocksNewAttempt => ActiveStatuses.Contains(Status);

    private bool IsGivenUp => Status == PaymentStatus.Declined && FailureReason is (NotProcessedByProviderReason or ProviderRejectedReason);

    public void AttachGatewayPayment(string gatewayPaymentId, DateTimeOffset now)
    {
        GatewayPaymentId ??= gatewayPaymentId;
        UpdatedAt = now;
    }

    public void RestartAttempt(DateTimeOffset now)
    {
        if (Status == PaymentStatus.Failed)
        {
            Status = PaymentStatus.Pending;
            FailureReason = null;
            UpdatedAt = now;
        }
    }

    public bool Approve(string? gatewayPaymentId, DateTimeOffset now)
    {
        if (!IsAwaitingResult)
        {
            return false;
        }

        if (gatewayPaymentId is not null)
        {
            GatewayPaymentId ??= gatewayPaymentId;
        }

        Status = PaymentStatus.Approved;
        FailureReason = null;
        CompletedAt = now;
        UpdatedAt = now;
        return true;
    }

    public bool Decline(string? gatewayPaymentId, string reason, DateTimeOffset now)
    {
        if (!IsAwaitingResult)
        {
            return false;
        }

        if (gatewayPaymentId is not null)
        {
            GatewayPaymentId ??= gatewayPaymentId;
        }

        Status = PaymentStatus.Declined;
        FailureReason = reason;
        CompletedAt = now;
        UpdatedAt = now;
        return true;
    }

    public bool AcceptLateApproval(string? gatewayPaymentId, DateTimeOffset now)
    {
        if (!IsGivenUp)
        {
            return false;
        }

        if (gatewayPaymentId is not null)
        {
            GatewayPaymentId ??= gatewayPaymentId;
        }

        Status = PaymentStatus.RefundPending;
        CompletedAt = now;
        UpdatedAt = now;
        return true;
    }

    public bool RefuseApproval(string? gatewayPaymentId, string reason, DateTimeOffset now)
    {
        if (!IsAwaitingResult && !IsGivenUp)
        {
            return false;
        }

        if (gatewayPaymentId is not null)
        {
            GatewayPaymentId ??= gatewayPaymentId;
        }

        Status = PaymentStatus.RefundPending;
        FailureReason = reason;
        CompletedAt = now;
        UpdatedAt = now;
        return true;
    }

    public void RecordProviderCheck(DateTimeOffset now) => UpdatedAt = now;

    public void Fail(string reason, DateTimeOffset now)
    {
        if (Status == PaymentStatus.Pending)
        {
            Status = PaymentStatus.Failed;
            FailureReason = reason;
            UpdatedAt = now;
        }
    }

    public bool RequestRefund(DateTimeOffset now)
    {
        if (Status != PaymentStatus.Approved)
        {
            return false;
        }

        Status = PaymentStatus.RefundPending;
        UpdatedAt = now;
        return true;
    }

    public bool MarkRefunded(DateTimeOffset now)
    {
        if (Status is not (PaymentStatus.RefundPending or PaymentStatus.Approved) && !IsAwaitingResult && !IsGivenUp)
        {
            return false;
        }

        Status = PaymentStatus.Refunded;
        RefundedAt = now;
        UpdatedAt = now;
        return true;
    }
}

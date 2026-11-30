namespace RaizesDoNordeste.PaymentGatewayMock;

public sealed class PaymentStore(TimeProvider timeProvider)
{
    public const string DeclinedCardToken = "tok_declined";
    public const string InsufficientFunds = "INSUFFICIENT_FUNDS";

    private readonly Lock _gate = new();
    private readonly Dictionary<string, GatewayPayment> _byId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _byIdempotencyKey = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, string> _latestByReference = [];
    private readonly Dictionary<string, string> _refundKeys = new(StringComparer.Ordinal);

    public CreateOutcome Create(Guid reference, decimal amount, GatewayMethod method, string? cardToken, string idempotencyKey)
    {
        lock (_gate)
        {
            if (_byIdempotencyKey.TryGetValue(idempotencyKey, out var existingId))
            {
                var existing = _byId[existingId];
                var matches = existing.Reference == reference && existing.Amount == amount && existing.Method == method;
                return new CreateOutcome(matches ? CreateResult.Replayed : CreateResult.IdempotencyMismatch, existing.ToBody());
            }

            var now = timeProvider.GetUtcNow();
            var declined = method != GatewayMethod.Pix && string.Equals(cardToken, DeclinedCardToken, StringComparison.Ordinal);
            var payment = new GatewayPayment
            {
                Id = "pay_" + Guid.CreateVersion7().ToString("N"),
                Reference = reference,
                Amount = amount,
                Method = method,
                IdempotencyKey = idempotencyKey,
                Status = method == GatewayMethod.Pix ? GatewayStatus.Pending : declined ? GatewayStatus.Declined : GatewayStatus.Approved,
                DeclineReason = declined ? InsufficientFunds : null,
                CreatedAt = now,
                UpdatedAt = now
            };
            _byId[payment.Id] = payment;
            _byIdempotencyKey[idempotencyKey] = payment.Id;
            _latestByReference[reference] = payment.Id;
            return new CreateOutcome(CreateResult.Created, payment.ToBody());
        }
    }

    public PaymentBody? FindByReference(Guid reference)
    {
        lock (_gate)
        {
            return _latestByReference.TryGetValue(reference, out var id) ? _byId[id].ToBody() : null;
        }
    }

    public PaymentBody? ConfirmPix(string id)
    {
        lock (_gate)
        {
            if (!_byId.TryGetValue(id, out var payment) || payment.Status != GatewayStatus.Pending)
            {
                return null;
            }

            payment.Status = GatewayStatus.Approved;
            payment.UpdatedAt = timeProvider.GetUtcNow();
            return payment.ToBody();
        }
    }

    public RefundOutcome Refund(string id, string idempotencyKey)
    {
        lock (_gate)
        {
            if (!_byId.TryGetValue(id, out var payment))
            {
                return new RefundOutcome(RefundResult.NotFound, null);
            }

            if (payment.Status == GatewayStatus.Refunded)
            {
                _refundKeys[idempotencyKey] = id;
                return new RefundOutcome(RefundResult.Replayed, payment.ToBody());
            }

            if (payment.Status != GatewayStatus.Approved)
            {
                return new RefundOutcome(RefundResult.NotRefundable, payment.ToBody());
            }

            payment.Status = GatewayStatus.Refunded;
            payment.UpdatedAt = timeProvider.GetUtcNow();
            _refundKeys[idempotencyKey] = id;
            return new RefundOutcome(RefundResult.Refunded, payment.ToBody());
        }
    }
}

public enum CreateResult
{
    Created,
    Replayed,
    IdempotencyMismatch
}

public sealed record CreateOutcome(CreateResult Result, PaymentBody Payment);

public enum RefundResult
{
    Refunded,
    Replayed,
    NotFound,
    NotRefundable
}

public sealed record RefundOutcome(RefundResult Result, PaymentBody? Payment);

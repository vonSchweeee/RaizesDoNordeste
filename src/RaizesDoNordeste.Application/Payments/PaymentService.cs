using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Orders;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Application.Payments;

public sealed class PaymentService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IPaymentGateway gateway,
    IWebhookSignatureVerifier signatureVerifier,
    PaymentResultProcessor processor,
    PaymentRefunds refunds,
    TimeProvider timeProvider)
{
    private const int MaximumWebhookAttempts = 3;

    private static readonly Dictionary<string, GatewayPaymentStatus> WebhookTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["payment.approved"] = GatewayPaymentStatus.Approved,
        ["payment.declined"] = GatewayPaymentStatus.Declined,
        ["payment.refunded"] = GatewayPaymentStatus.Refunded,
        ["payment.pending"] = GatewayPaymentStatus.Pending
    };

    public async Task<PaymentResult> RequestAsync(
        Guid orderId,
        RequestPaymentRequest request,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var key = Errors.RequireIdempotencyKey(idempotencyKey);
        var role = currentUser.RequireRole();
        if (!OrderPermissions.CanRequestPayment(role))
        {
            throw DomainException.Forbidden(ErrorCodes.Forbidden, "Your role cannot request payments.");
        }

        var method = request.Method!.Value;
        var order = await db.Orders.FindVisibleAsync(currentUser, orderId, cancellationToken);

        var existing = await db.Payments.FirstOrDefaultAsync(
            payment => payment.OrderId == orderId && payment.IdempotencyKey == key,
            cancellationToken);
        if (existing is not null)
        {
            if (existing.Method != method)
            {
                throw KeyReused();
            }

            if (existing.Status != PaymentStatus.Failed)
            {
                return new PaymentResult(PaymentMapper.ToResponse(existing), true);
            }

            EnsureAwaitingPayment(order);
            return await SubmitAsync(existing, request.CardToken, cancellationToken);
        }

        EnsureAwaitingPayment(order);

        if (await db.Payments.AnyAsync(
                payment => payment.OrderId == orderId && Payment.ActiveStatuses.Contains(payment.Status),
                cancellationToken))
        {
            throw PaymentInProgress();
        }

        var now = timeProvider.GetUtcNow();
        var created = new Payment(order.Id, method, order.Total, key, now);
        order.RecordPaymentRequest(now);
        db.Payments.Add(created);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (db.IsUniqueViolation(exception) || exception is DbUpdateConcurrencyException)
        {
            db.ClearChanges();
            var concurrent = await db.Payments.AsNoTracking().FirstOrDefaultAsync(
                payment => payment.OrderId == orderId && payment.IdempotencyKey == key,
                cancellationToken);
            if (concurrent is null && exception is DbUpdateConcurrencyException)
            {
                throw;
            }

            if (concurrent is null)
            {
                throw PaymentInProgress();
            }

            if (concurrent.Method != method)
            {
                throw KeyReused();
            }

            return new PaymentResult(PaymentMapper.ToResponse(concurrent), true);
        }

        return await SubmitAsync(created, request.CardToken, cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentResponse>> ListAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking().FindVisibleAsync(currentUser, orderId, cancellationToken);
        var payments = await db.Payments
            .AsNoTracking()
            .Where(payment => payment.OrderId == order.Id)
            .OrderBy(payment => payment.RequestedAt)
            .ToListAsync(cancellationToken);
        return payments.Select(PaymentMapper.ToResponse).ToList();
    }

    public async Task<WebhookAcknowledgement> HandleWebhookAsync(string? signatureHeader, string rawBody, CancellationToken cancellationToken)
    {
        if (!signatureVerifier.IsValid(signatureHeader, rawBody))
        {
            throw DomainException.Unauthorized(ErrorCodes.InvalidWebhookSignature, "Invalid or expired webhook signature.");
        }

        var payload = ParsePayload(rawBody);
        var eventId = payload.EventId!;
        var status = WebhookTypes[payload.Type!];
        var reference = payload.Reference!.Value;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var outcome = await db.ExecuteInTransactionAsync(
                    async token =>
                    {
                        if (await db.PaymentWebhookEvents.AnyAsync(webhookEvent => webhookEvent.EventId == eventId, token))
                        {
                            return (Duplicate: true, RefundRequired: false);
                        }

                        var payment = await db.Payments.FirstOrDefaultAsync(candidate => candidate.Id == reference, token)
                            ?? throw DomainException.NotFound(ErrorCodes.PaymentNotFound, "Payment not found.");
                        db.PaymentWebhookEvents.Add(new PaymentWebhookEvent(eventId, payment.Id, payload.Type!, rawBody, timeProvider.GetUtcNow()));
                        var applied = await processor.ApplyCoreAsync(payment.Id, status, payload.PaymentId, payload.DeclineReason, payload.Amount, token);
                        return (Duplicate: false, applied.RefundRequired);
                    },
                    cancellationToken);

                if (outcome.RefundRequired)
                {
                    await refunds.TryRefundAsync(reference, cancellationToken);
                }

                return new WebhookAcknowledgement(eventId, outcome.Duplicate);
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaximumWebhookAttempts)
            {
                db.ClearChanges();
            }
            catch (Exception exception) when (db.IsUniqueViolation(exception))
            {
                db.ClearChanges();
                if (await db.PaymentWebhookEvents.AnyAsync(webhookEvent => webhookEvent.EventId == eventId, cancellationToken))
                {
                    return new WebhookAcknowledgement(eventId, true);
                }

                if (attempt >= MaximumWebhookAttempts)
                {
                    throw;
                }
            }
        }
    }

    private async Task<PaymentResult> SubmitAsync(Payment payment, string? cardToken, CancellationToken cancellationToken)
    {
        if (payment.Status == PaymentStatus.Failed)
        {
            payment.RestartAttempt(timeProvider.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
        }

        GatewayPaymentResult result;
        try
        {
            result = await gateway.CreatePaymentAsync(
                new GatewayPaymentRequest(payment.Id, payment.Amount, payment.Method, cardToken, payment.Id.ToString("N")),
                cancellationToken);
        }
        catch (PaymentGatewayUnavailableException)
        {
            await RecordUnavailableAsync(payment, cancellationToken);
            throw new DomainException(
                ErrorKind.Unavailable,
                ErrorCodes.PaymentGatewayUnavailable,
                "The payment provider is unavailable. Retry later with the same Idempotency-Key.",
                new Dictionary<string, object?> { ["paymentId"] = payment.Id });
        }
        catch (PaymentGatewayRejectedException exception)
        {
            await processor.ApplyAsync(payment.Id, GatewayPaymentStatus.Declined, null, Payment.ProviderRejectedReason, null, cancellationToken);
            throw new DomainException(
                ErrorKind.BadGateway,
                ErrorCodes.PaymentProviderRejected,
                "The payment provider rejected the request. Start a new attempt with a new Idempotency-Key.",
                new Dictionary<string, object?> { ["paymentId"] = payment.Id, ["providerStatus"] = exception.StatusCode });
        }

        var applied = await processor.ApplyAsync(payment.Id, result.Status, result.GatewayPaymentId, result.DeclineReason, result.Amount, cancellationToken);
        if (applied.FailureReason == Payment.AmountMismatchReason)
        {
            throw new DomainException(
                ErrorKind.BadGateway,
                ErrorCodes.PaymentAmountMismatch,
                "The payment provider approved a different amount, so the charge is being refunded. Start a new attempt with a new Idempotency-Key.",
                new Dictionary<string, object?> { ["paymentId"] = applied.Id });
        }

        if (applied.Status == PaymentStatus.Declined)
        {
            throw new DomainException(
                ErrorKind.PaymentDeclined,
                ErrorCodes.PaymentDeclined,
                $"The payment was declined by the provider ({applied.FailureReason}). Try another payment method.",
                new Dictionary<string, object?> { ["paymentId"] = applied.Id, ["declineReason"] = applied.FailureReason });
        }

        return new PaymentResult(PaymentMapper.ToResponse(applied), false);
    }

    private async Task RecordUnavailableAsync(Payment payment, CancellationToken cancellationToken)
    {
        payment.Fail("GATEWAY_UNAVAILABLE", timeProvider.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ClearChanges();
        }
    }

    private static void EnsureAwaitingPayment(Order order)
    {
        if (order.Status != OrderStatus.AwaitingPayment)
        {
            throw DomainException.Conflict(
                ErrorCodes.OrderNotAwaitingPayment,
                $"The order is {order.Status.ToUpperSnakeCase()} and cannot receive payments.");
        }
    }

    private static PaymentWebhookPayload ParsePayload(string rawBody)
    {
        PaymentWebhookPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<PaymentWebhookPayload>(rawBody, JsonDefaults.Gateway);
        }
        catch (JsonException)
        {
            throw InvalidPayload("The payload is not valid JSON.");
        }

        if (payload is null ||
            string.IsNullOrWhiteSpace(payload.EventId) ||
            payload.EventId.Length > 100 ||
            payload.Type is null ||
            !WebhookTypes.ContainsKey(payload.Type) ||
            payload.Reference is null)
        {
            throw InvalidPayload("The payload must contain event_id, a known type and reference.");
        }

        if (WebhookTypes[payload.Type] == GatewayPaymentStatus.Approved && payload.Amount is null)
        {
            throw InvalidPayload("An approval must contain the approved amount.");
        }

        return payload;
    }

    private static DomainException InvalidPayload(string message) =>
        new(ErrorKind.Validation, ErrorCodes.InvalidWebhookPayload, message);

    private static DomainException KeyReused() =>
        DomainException.Conflict(ErrorCodes.IdempotencyKeyReused, "This Idempotency-Key was already used with a different request.");

    private static DomainException PaymentInProgress() =>
        DomainException.Conflict(ErrorCodes.PaymentInProgress, "A payment is already pending or approved for this order.");
}

using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Application.Payments;

public sealed record RequestPaymentRequest(PaymentMethod? Method, string? CardToken);

public sealed record PaymentResponse(
    Guid Id,
    Guid OrderId,
    PaymentMethod Method,
    PaymentStatus Status,
    decimal Amount,
    string? GatewayPaymentId,
    string? FailureReason,
    DateTimeOffset RequestedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? RefundedAt);

public sealed record PaymentResult(PaymentResponse Payment, bool Replayed);

public sealed record PaymentWebhookPayload(
    string? EventId,
    string? Type,
    string? PaymentId,
    Guid? Reference,
    decimal? Amount,
    string? DeclineReason,
    DateTimeOffset? OccurredAt);

public sealed record WebhookAcknowledgement(string EventId, bool Duplicate);

public static class PaymentMapper
{
    public static PaymentResponse ToResponse(Payment payment) => new(
        payment.Id,
        payment.OrderId,
        payment.Method,
        payment.Status,
        payment.Amount,
        payment.GatewayPaymentId,
        payment.FailureReason,
        payment.RequestedAt,
        payment.CompletedAt,
        payment.RefundedAt);
}

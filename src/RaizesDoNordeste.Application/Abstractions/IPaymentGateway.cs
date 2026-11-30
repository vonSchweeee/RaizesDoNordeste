using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Application.Abstractions;

public interface IPaymentGateway
{
    Task<GatewayPaymentResult> CreatePaymentAsync(GatewayPaymentRequest request, CancellationToken cancellationToken);

    Task<GatewayPaymentResult?> FindPaymentAsync(Guid reference, CancellationToken cancellationToken);

    Task<GatewayPaymentResult> RefundAsync(string gatewayPaymentId, string idempotencyKey, CancellationToken cancellationToken);
}

public sealed record GatewayPaymentRequest(
    Guid Reference,
    decimal Amount,
    PaymentMethod Method,
    string? CardToken,
    string IdempotencyKey);

public sealed record GatewayPaymentResult(string GatewayPaymentId, GatewayPaymentStatus Status, string? DeclineReason, decimal? Amount);

public enum GatewayPaymentStatus
{
    Pending,
    Approved,
    Declined,
    Refunded
}

public sealed class PaymentGatewayUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public sealed class PaymentGatewayRejectedException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

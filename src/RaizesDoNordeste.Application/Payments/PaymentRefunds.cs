using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Application.Payments;

public sealed class PaymentRefunds(
    IAppDbContext db,
    IPaymentGateway gateway,
    AuditTrail auditTrail,
    TimeProvider timeProvider,
    ILogger<PaymentRefunds> logger)
{
    public async Task<bool> TryRefundAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.FirstOrDefaultAsync(candidate => candidate.Id == paymentId, cancellationToken);
        if (payment is null || payment.Status != PaymentStatus.RefundPending)
        {
            return false;
        }

        if (payment.GatewayPaymentId is null)
        {
            logger.LogError("Payment {PaymentId} cannot be refunded automatically: it has no provider payment id. Manual action is required.", payment.Id);
            return await PostponeAsync(payment, cancellationToken);
        }

        GatewayPaymentResult result;
        try
        {
            result = await gateway.RefundAsync(payment.GatewayPaymentId, $"refund-{payment.Id:N}", cancellationToken);
        }
        catch (PaymentGatewayUnavailableException exception)
        {
            logger.LogWarning(exception, "Refund of payment {PaymentId} postponed: provider unavailable.", payment.Id);
            return await PostponeAsync(payment, cancellationToken);
        }
        catch (PaymentGatewayRejectedException exception)
        {
            return await ResolveRejectedRefundAsync(payment, exception, cancellationToken);
        }

        if (result.Status != GatewayPaymentStatus.Refunded)
        {
            return await PostponeAsync(payment, cancellationToken);
        }

        return await MarkRefundedAsync(payment, cancellationToken);
    }

    private async Task<bool> ResolveRejectedRefundAsync(Payment payment, PaymentGatewayRejectedException rejection, CancellationToken cancellationToken)
    {
        GatewayPaymentResult? current;
        try
        {
            current = await gateway.FindPaymentAsync(payment.Id, cancellationToken);
        }
        catch (Exception exception) when (exception is PaymentGatewayUnavailableException or PaymentGatewayRejectedException)
        {
            logger.LogWarning(exception, "Refund of payment {PaymentId} postponed: provider status unknown.", payment.Id);
            return await PostponeAsync(payment, cancellationToken);
        }

        if (current?.Status == GatewayPaymentStatus.Refunded)
        {
            return await MarkRefundedAsync(payment, cancellationToken);
        }

        logger.LogError(
            rejection,
            "Refund of payment {PaymentId} was rejected by the provider with {StatusCode}. Manual action is required.",
            payment.Id,
            rejection.StatusCode);
        return await PostponeAsync(payment, cancellationToken);
    }

    private async Task<bool> PostponeAsync(Payment payment, CancellationToken cancellationToken)
    {
        payment.RecordProviderCheck(timeProvider.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ClearChanges();
        }

        return false;
    }

    private async Task<bool> MarkRefundedAsync(Payment payment, CancellationToken cancellationToken)
    {
        if (!payment.MarkRefunded(timeProvider.GetUtcNow()))
        {
            return false;
        }

        var unitId = await db.Orders
            .Where(order => order.Id == payment.OrderId)
            .Select(order => (Guid?)order.UnitId)
            .FirstOrDefaultAsync(cancellationToken);
        auditTrail.Record(
            AuditAction.PaymentRefunded,
            nameof(Payment),
            payment.Id.ToString(),
            unitId,
            details: new { payment.OrderId, payment.Amount, payment.GatewayPaymentId });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ClearChanges();
            return false;
        }
    }
}

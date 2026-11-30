using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Payments;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Application.Maintenance;

public sealed record ReconciliationSummary(int Checked, int Resolved, int Refunded, bool ProviderUnavailable);

public sealed class PaymentReconciliationService(
    IAppDbContext db,
    IPaymentGateway gateway,
    PaymentResultProcessor processor,
    PaymentRefunds refunds,
    AuditTrail auditTrail,
    IOptions<OrderOptions> options,
    TimeProvider timeProvider,
    ILogger<PaymentReconciliationService> logger)
{
    public const string NotProcessedReason = Payment.NotProcessedByProviderReason;

    public async Task<ReconciliationSummary> RunOnceAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = timeProvider.GetUtcNow();
        var threshold = now.AddSeconds(-settings.ReconciliationDelaySeconds);
        var giveUpThreshold = now.AddMinutes(-settings.PendingPaymentFailureMinutes);

        var awaiting = await db.Payments
            .AsNoTracking()
            .Where(payment => (payment.Status == PaymentStatus.Pending || payment.Status == PaymentStatus.Failed) && payment.UpdatedAt <= threshold)
            .OrderBy(payment => payment.UpdatedAt)
            .Select(payment => new { payment.Id, payment.RequestedAt })
            .Take(settings.BatchSize)
            .ToListAsync(cancellationToken);

        var resolved = 0;
        foreach (var candidate in awaiting)
        {
            db.ClearChanges();
            try
            {
                var result = await gateway.FindPaymentAsync(candidate.Id, cancellationToken);
                if (result is not null && result.Status != GatewayPaymentStatus.Pending)
                {
                    await processor.ApplyAsync(candidate.Id, result.Status, result.GatewayPaymentId, result.DeclineReason, result.Amount, cancellationToken);
                    resolved++;
                }
                else if (result is null && candidate.RequestedAt <= giveUpThreshold && await GiveUpAsync(candidate.Id, cancellationToken))
                {
                    resolved++;
                }
                else
                {
                    await RecordCheckAsync(candidate.Id, cancellationToken);
                }
            }
            catch (PaymentGatewayUnavailableException exception)
            {
                logger.LogWarning(exception, "Payment reconciliation stopped: provider unavailable.");
                return new ReconciliationSummary(awaiting.Count, resolved, 0, true);
            }
            catch (PaymentGatewayRejectedException exception)
            {
                logger.LogError(exception, "Payment provider rejected the status query for payment {PaymentId}; skipping it.", candidate.Id);
                db.ClearChanges();
                try
                {
                    await RecordCheckAsync(candidate.Id, cancellationToken);
                }
                catch (DbUpdateConcurrencyException)
                {
                    logger.LogInformation("Payment {PaymentId} changed concurrently during reconciliation.", candidate.Id);
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation("Payment {PaymentId} changed concurrently during reconciliation.", candidate.Id);
            }
        }

        var refundIds = await db.Payments
            .AsNoTracking()
            .Where(payment => payment.Status == PaymentStatus.RefundPending)
            .OrderBy(payment => payment.UpdatedAt)
            .Select(payment => payment.Id)
            .Take(settings.BatchSize)
            .ToListAsync(cancellationToken);
        var refunded = 0;
        foreach (var paymentId in refundIds)
        {
            db.ClearChanges();
            if (await refunds.TryRefundAsync(paymentId, cancellationToken))
            {
                refunded++;
            }
        }

        db.ClearChanges();
        return new ReconciliationSummary(awaiting.Count, resolved, refunded, false);
    }

    private async Task RecordCheckAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.FirstAsync(candidate => candidate.Id == paymentId, cancellationToken);
        if (payment.IsAwaitingResult)
        {
            payment.RecordProviderCheck(timeProvider.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<bool> GiveUpAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.FirstAsync(candidate => candidate.Id == paymentId, cancellationToken);
        if (!payment.Decline(null, NotProcessedReason, timeProvider.GetUtcNow()))
        {
            return false;
        }

        var unitId = await db.Orders.Where(order => order.Id == payment.OrderId).Select(order => (Guid?)order.UnitId).FirstOrDefaultAsync(cancellationToken);
        auditTrail.Record(
            AuditAction.PaymentDeclined,
            nameof(Payment),
            payment.Id.ToString(),
            unitId,
            NotProcessedReason,
            new { payment.OrderId, payment.Amount, payment.Method });
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}

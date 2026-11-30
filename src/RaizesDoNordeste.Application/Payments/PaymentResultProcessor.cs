using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Loyalty;
using RaizesDoNordeste.Application.Orders;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Application.Payments;

public sealed record PaymentApplyOutcome(Payment Payment, bool RefundRequired);

public sealed class PaymentResultProcessor(
    IAppDbContext db,
    LoyaltyLedger loyaltyLedger,
    PaymentRefunds refunds,
    OrderCancellation cancellation,
    AuditTrail auditTrail,
    TimeProvider timeProvider,
    ILogger<PaymentResultProcessor> logger)
{
    private const int MaximumAttempts = 3;

    public async Task<Payment> ApplyAsync(
        Guid paymentId,
        GatewayPaymentStatus status,
        string? gatewayPaymentId,
        string? declineReason,
        decimal? approvedAmount,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var outcome = await db.ExecuteInTransactionAsync(
                    token => ApplyCoreAsync(paymentId, status, gatewayPaymentId, declineReason, approvedAmount, token),
                    cancellationToken);
                if (outcome.RefundRequired)
                {
                    await refunds.TryRefundAsync(paymentId, cancellationToken);
                }

                return outcome.Payment;
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaximumAttempts)
            {
                db.ClearChanges();
            }
        }
    }

    public async Task<PaymentApplyOutcome> ApplyCoreAsync(
        Guid paymentId,
        GatewayPaymentStatus status,
        string? gatewayPaymentId,
        string? declineReason,
        decimal? approvedAmount,
        CancellationToken cancellationToken)
    {
        var payment = await db.Payments.FirstAsync(candidate => candidate.Id == paymentId, cancellationToken);
        var order = await db.Orders.FirstAsync(candidate => candidate.Id == payment.OrderId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var previousStatus = payment.Status;
        var refundRequired = false;

        switch (status)
        {
            case GatewayPaymentStatus.Approved when approvedAmount is { } charged &&
                                                   charged != payment.Amount &&
                                                   payment.RefuseApproval(gatewayPaymentId, Payment.AmountMismatchReason, now):
                logger.LogError(
                    "Payment {PaymentId} was approved for {ChargedAmount} instead of {Amount}; requesting refund.",
                    payment.Id,
                    charged,
                    payment.Amount);
                auditTrail.Record(
                    AuditAction.PaymentDeclined,
                    nameof(Payment),
                    payment.Id.ToString(),
                    order.UnitId,
                    Payment.AmountMismatchReason,
                    new { payment.OrderId, payment.Amount, chargedAmount = charged, payment.Method, payment.GatewayPaymentId });
                refundRequired = true;
                break;
            case GatewayPaymentStatus.Approved when payment.Approve(gatewayPaymentId, now):
                auditTrail.Record(
                    AuditAction.PaymentApproved,
                    nameof(Payment),
                    payment.Id.ToString(),
                    order.UnitId,
                    details: new { payment.OrderId, payment.Amount, payment.Method, payment.GatewayPaymentId });
                if (order.Status == OrderStatus.AwaitingPayment)
                {
                    order.MarkPaid(now);
                    await EarnPointsAsync(order, now, cancellationToken);
                }
                else
                {
                    logger.LogWarning(
                        "Payment {PaymentId} approved for order {OrderId} in status {Status}; requesting refund.",
                        payment.Id,
                        order.Id,
                        order.Status);
                    payment.RequestRefund(now);
                    refundRequired = true;
                }

                break;
            case GatewayPaymentStatus.Approved when payment.AcceptLateApproval(gatewayPaymentId, now):
                logger.LogWarning(
                    "Payment {PaymentId} was approved by the provider after it had been given up; requesting refund.",
                    payment.Id);
                auditTrail.Record(
                    AuditAction.PaymentApproved,
                    nameof(Payment),
                    payment.Id.ToString(),
                    order.UnitId,
                    details: new { payment.OrderId, payment.Amount, payment.Method, payment.GatewayPaymentId, lateApproval = true });
                refundRequired = true;
                break;
            case GatewayPaymentStatus.Declined when payment.Decline(gatewayPaymentId, declineReason ?? "DECLINED", now):
                auditTrail.Record(
                    AuditAction.PaymentDeclined,
                    nameof(Payment),
                    payment.Id.ToString(),
                    order.UnitId,
                    payment.FailureReason,
                    new { payment.OrderId, payment.Amount, payment.Method, payment.GatewayPaymentId });
                break;
            case GatewayPaymentStatus.Refunded when payment.MarkRefunded(now):
                auditTrail.Record(
                    AuditAction.PaymentRefunded,
                    nameof(Payment),
                    payment.Id.ToString(),
                    order.UnitId,
                    details: new { payment.OrderId, payment.Amount, payment.GatewayPaymentId });
                if (previousStatus is PaymentStatus.Pending or PaymentStatus.Failed)
                {
                    logger.LogWarning(
                        "Payment {PaymentId} was reported refunded by the provider before its approval was applied.",
                        payment.Id);
                }

                if (previousStatus == PaymentStatus.Approved && order.Status is OrderStatus.Paid or OrderStatus.InPreparation)
                {
                    await db.SaveChangesAsync(cancellationToken);
                    await db.Orders.Include(candidate => candidate.Items).FirstAsync(candidate => candidate.Id == order.Id, cancellationToken);
                    await cancellation.CancelAsync(order, null, OrderCancellation.RefundedByProviderReason, cancellationToken);
                }
                else if (previousStatus == PaymentStatus.Approved)
                {
                    logger.LogWarning(
                        "Payment {PaymentId} of order {OrderId} was refunded by the provider after the order reached {Status}; the order is kept and the refund needs manual follow-up.",
                        payment.Id,
                        order.Id,
                        order.Status);
                }

                break;
            case GatewayPaymentStatus.Pending:
                payment.RestartAttempt(now);
                if (gatewayPaymentId is not null)
                {
                    payment.AttachGatewayPayment(gatewayPaymentId, now);
                }

                break;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new PaymentApplyOutcome(payment, refundRequired);
    }

    private async Task EarnPointsAsync(Order order, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (order.CustomerId is not { } customerId)
        {
            return;
        }

        var hasConsent = await db.Users
            .Where(user => user.Id == customerId)
            .Select(user => user.HasLoyaltyConsent)
            .FirstOrDefaultAsync(cancellationToken);
        var points = LoyaltyPolicy.PointsEarnedFor(order.Total);
        if (!hasConsent || points == 0)
        {
            return;
        }

        await loyaltyLedger.CreditAsync(customerId, order.Id, LoyaltyTransactionType.Earn, points, now, cancellationToken);
        order.RecordPointsEarned(points);
    }
}

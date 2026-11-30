using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Inventory;
using RaizesDoNordeste.Application.Loyalty;
using RaizesDoNordeste.Application.Payments;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Inventory;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Application.Orders;

public sealed class OrderCancellation(
    IAppDbContext db,
    StockLedger stockLedger,
    LoyaltyLedger loyaltyLedger,
    PaymentRefunds refunds,
    AuditTrail auditTrail,
    TimeProvider timeProvider)
{
    public const string PaymentTimeoutReason = "PAYMENT_TIMEOUT";

    public const string RefundedByProviderReason = "PAYMENT_REFUNDED_BY_PROVIDER";

    public async Task CancelAsync(Order order, Guid? actorUserId, string reason, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var refundIds = await db.ExecuteInTransactionAsync(
            async token =>
            {
                var previousStatus = order.Status;
                order.Cancel(actorUserId, reason, now);

                foreach (var line in order.Items.GroupBy(item => item.ProductId).OrderBy(line => line.Key))
                {
                    var quantity = line.Sum(item => item.Quantity);
                    await stockLedger.IncreaseAsync(order.UnitId, line.Key, quantity, now, token);
                    db.InventoryMovements.Add(new InventoryMovement(
                        order.UnitId,
                        line.Key,
                        InventoryMovementType.OrderRelease,
                        quantity,
                        reason,
                        order.Id,
                        actorUserId,
                        now));
                }

                var pointsReturned = 0;
                var pointsReversed = 0;
                if (order.CustomerId is { } customerId)
                {
                    if (order.PointsRedeemed > 0)
                    {
                        await loyaltyLedger.CreditAsync(customerId, order.Id, LoyaltyTransactionType.RedeemRefund, order.PointsRedeemed, now, token);
                        pointsReturned = order.PointsRedeemed;
                    }

                    if (order.PointsEarned > 0)
                    {
                        pointsReversed = await loyaltyLedger.DebitUpToAsync(
                            customerId,
                            order.Id,
                            LoyaltyTransactionType.EarnReversal,
                            order.PointsEarned,
                            now,
                            token);
                        order.ClearPointsEarned();
                    }
                }

                var approvedPayments = await db.Payments
                    .Where(payment => payment.OrderId == order.Id && payment.Status == PaymentStatus.Approved)
                    .ToListAsync(token);
                foreach (var payment in approvedPayments)
                {
                    payment.RequestRefund(now);
                }

                auditTrail.Record(
                    AuditAction.OrderCancelled,
                    nameof(Order),
                    order.Id.ToString(),
                    order.UnitId,
                    reason,
                    new { previousStatus, pointsReturned, pointsReversed, refundRequested = approvedPayments.Count > 0 });
                await db.SaveChangesAsync(token);
                return approvedPayments.Select(payment => payment.Id).ToList();
            },
            cancellationToken);

        foreach (var paymentId in refundIds)
        {
            await refunds.TryRefundAsync(paymentId, cancellationToken);
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Orders;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Application.Maintenance;

public sealed class OrderExpirationService(
    IAppDbContext db,
    OrderCancellation cancellation,
    IOptions<OrderOptions> options,
    TimeProvider timeProvider,
    ILogger<OrderExpirationService> logger)
{
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = timeProvider.GetUtcNow();
        var threshold = now.AddMinutes(-settings.PaymentExpirationMinutes);
        var pendingThreshold = now.AddMinutes(-Math.Max(settings.PaymentExpirationMinutes, settings.PendingPaymentExpirationMinutes));
        var activePayments = db.Payments
            .Where(payment => payment.Status == PaymentStatus.Pending ||
                              payment.Status == PaymentStatus.Failed ||
                              payment.Status == PaymentStatus.Approved)
            .Select(payment => payment.OrderId);
        var approvedPayments = db.Payments
            .Where(payment => payment.Status == PaymentStatus.Approved)
            .Select(payment => payment.OrderId);

        var expiredIds = await db.Orders
            .AsNoTracking()
            .Where(order => order.Status == OrderStatus.AwaitingPayment &&
                            ((order.CreatedAt <= threshold && !activePayments.Contains(order.Id)) ||
                             (order.CreatedAt <= pendingThreshold && !approvedPayments.Contains(order.Id))))
            .OrderBy(order => order.CreatedAt)
            .Select(order => order.Id)
            .Take(settings.BatchSize)
            .ToListAsync(cancellationToken);

        var expired = 0;
        foreach (var orderId in expiredIds)
        {
            db.ClearChanges();
            try
            {
                var order = await db.Orders
                    .Include(candidate => candidate.Items)
                    .Include(candidate => candidate.StatusHistory)
                    .AsSplitQuery()
                    .FirstAsync(candidate => candidate.Id == orderId, cancellationToken);
                if (order.Status != OrderStatus.AwaitingPayment)
                {
                    continue;
                }

                await cancellation.CancelAsync(order, null, OrderCancellation.PaymentTimeoutReason, cancellationToken);
                expired++;
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation("Order {OrderId} changed concurrently during expiration.", orderId);
            }
        }

        db.ClearChanges();
        return expired;
    }
}

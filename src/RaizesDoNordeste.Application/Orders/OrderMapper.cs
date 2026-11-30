using Microsoft.Extensions.Options;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Payments;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Application.Orders;

public sealed class OrderMapper(ICurrentUser currentUser, IOptions<OrderOptions> options)
{
    public OrderResponse ToResponse(Order order, IEnumerable<Payment> payments)
    {
        var attempts = payments.OrderBy(payment => payment.RequestedAt).ToList();
        return new OrderResponse(
            order.Id,
            OrderAccess.ReferenceOf(order.Id),
            OrderAccess.CanSeePickupCode(order, currentUser) ? order.Code : null,
            order.UnitId,
            order.CustomerId,
            order.Channel,
            order.Status,
            order.Subtotal,
            order.PromotionDiscountSource,
            order.PromotionDiscountPercent,
            order.PromotionDiscountAmount,
            order.CampaignId,
            order.PointsRedeemed,
            order.PointsDiscountAmount,
            order.ManualDiscountAmount,
            order.ManualDiscountReason,
            order.Total,
            order.PointsEarned,
            order.CreatedAt,
            ExpiresAt(order, attempts),
            order.PaidAt,
            order.CancelledAt,
            order.CancellationReason,
            OrderStateMachine.NextStatuses(order.Status).ToList(),
            order.Items
                .Select(item => new OrderItemResponse(item.ProductId, item.ProductName, item.UnitPrice, item.Quantity, item.Notes, item.LineTotal))
                .ToList(),
            order.StatusHistory
                .OrderBy(entry => entry.ChangedAt)
                .ThenBy(entry => entry.Id)
                .Select(entry => new OrderStatusHistoryResponse(entry.FromStatus, entry.ToStatus, entry.ChangedByUserId, entry.Reason, entry.ChangedAt))
                .ToList(),
            attempts.Select(PaymentMapper.ToResponse).ToList());
    }

    private DateTimeOffset? ExpiresAt(Order order, IReadOnlyList<Payment> attempts)
    {
        if (order.Status != OrderStatus.AwaitingPayment || attempts.Any(payment => payment.Status == PaymentStatus.Approved))
        {
            return null;
        }

        var settings = options.Value;
        var minutes = attempts.Any(payment => payment.IsAwaitingResult)
            ? Math.Max(settings.PaymentExpirationMinutes, settings.PendingPaymentExpirationMinutes)
            : settings.PaymentExpirationMinutes;
        return order.CreatedAt.AddMinutes(minutes);
    }
}

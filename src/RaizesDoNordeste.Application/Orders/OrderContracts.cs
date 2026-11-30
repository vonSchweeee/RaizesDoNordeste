using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Payments;
using RaizesDoNordeste.Domain.Orders;

namespace RaizesDoNordeste.Application.Orders;

public sealed record CreateOrderRequest(
    Guid UnitId,
    OrderChannel? Channel,
    IReadOnlyList<CreateOrderItemRequest>? Items,
    Guid? CampaignId,
    int? PointsToRedeem);

public sealed record CreateOrderItemRequest(Guid ProductId, int Quantity, string? Notes);

public sealed record ChangeOrderStatusRequest(OrderStatus? Status, string? PickupCode);

public sealed record CancelOrderRequest(string Reason);

public sealed record ManualDiscountRequest(decimal? Amount, string Reason);

public sealed record OrderQuery(
    Guid? UnitId,
    OrderStatus? Status,
    OrderChannel? Channel,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int? Page,
    int? PageSize)
{
    public PagedRequest Paging => new(Page, PageSize);
}

public sealed record OrderResponse(
    Guid Id,
    string Reference,
    string? PickupCode,
    Guid UnitId,
    Guid? CustomerId,
    OrderChannel Channel,
    OrderStatus Status,
    decimal Subtotal,
    PromotionDiscountSource PromotionDiscountSource,
    decimal PromotionDiscountPercent,
    decimal PromotionDiscountAmount,
    Guid? CampaignId,
    int PointsRedeemed,
    decimal PointsDiscountAmount,
    decimal ManualDiscountAmount,
    string? ManualDiscountReason,
    decimal Total,
    int PointsEarned,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? PaidAt,
    DateTimeOffset? CancelledAt,
    string? CancellationReason,
    IReadOnlyList<OrderStatus> NextStatuses,
    IReadOnlyList<OrderItemResponse> Items,
    IReadOnlyList<OrderStatusHistoryResponse> StatusHistory,
    IReadOnlyList<PaymentResponse> Payments);

public sealed record OrderItemResponse(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity, string? Notes, decimal LineTotal);

public sealed record OrderStatusHistoryResponse(OrderStatus? FromStatus, OrderStatus ToStatus, Guid? ChangedByUserId, string? Reason, DateTimeOffset ChangedAt);

public sealed record OrderSummaryResponse(
    Guid Id,
    string Reference,
    Guid UnitId,
    Guid? CustomerId,
    OrderChannel Channel,
    OrderStatus Status,
    decimal Total,
    int ItemCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PaidAt);

public sealed record KitchenQueueItemResponse(
    Guid OrderId,
    string Reference,
    OrderChannel Channel,
    OrderStatus Status,
    DateTimeOffset? PaidAt,
    int WaitingMinutes,
    IReadOnlyList<KitchenQueueLineResponse> Items);

public sealed record KitchenQueueLineResponse(string ProductName, int Quantity, string? Notes);

public sealed record OrderResult(OrderResponse Order, bool Replayed);

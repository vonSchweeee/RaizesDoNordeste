namespace RaizesDoNordeste.Domain.Orders;

public enum OrderStatus
{
    AwaitingPayment,
    Paid,
    InPreparation,
    Ready,
    Delivered,
    Cancelled
}

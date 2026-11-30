namespace RaizesDoNordeste.Domain.Orders;

public static class OrderStateMachine
{
    private static readonly IReadOnlyDictionary<OrderStatus, OrderStatus[]> AllowedTransitions =
        new Dictionary<OrderStatus, OrderStatus[]>
        {
            [OrderStatus.AwaitingPayment] = [OrderStatus.Paid, OrderStatus.Cancelled],
            [OrderStatus.Paid] = [OrderStatus.InPreparation, OrderStatus.Cancelled],
            [OrderStatus.InPreparation] = [OrderStatus.Ready, OrderStatus.Cancelled],
            [OrderStatus.Ready] = [OrderStatus.Delivered],
            [OrderStatus.Delivered] = [],
            [OrderStatus.Cancelled] = []
        };

    public static bool CanTransition(OrderStatus from, OrderStatus to) => AllowedTransitions[from].Contains(to);

    public static IReadOnlyCollection<OrderStatus> NextStatuses(OrderStatus from) => AllowedTransitions[from];
}

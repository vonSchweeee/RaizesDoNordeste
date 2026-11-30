using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Domain.Orders;

public static class OrderPermissions
{
    public static bool CanPlaceOrder(UserRole role, OrderChannel channel) => role switch
    {
        UserRole.Customer => channel is OrderChannel.App or OrderChannel.Web or OrderChannel.Pickup or OrderChannel.Kiosk,
        UserRole.Kiosk => channel is OrderChannel.Kiosk,
        UserRole.Attendant or UserRole.Manager => channel is OrderChannel.Counter,
        _ => false
    };

    public static bool CanSetStatus(UserRole role, OrderStatus target) => role switch
    {
        UserRole.Kitchen => target is OrderStatus.InPreparation or OrderStatus.Ready,
        UserRole.Attendant => target is OrderStatus.Delivered,
        UserRole.Manager or UserRole.Admin => target is OrderStatus.InPreparation or OrderStatus.Ready or OrderStatus.Delivered,
        _ => false
    };

    public static bool CanCancel(UserRole role, OrderStatus current) => role switch
    {
        UserRole.Customer or UserRole.Attendant => current is OrderStatus.AwaitingPayment or OrderStatus.Paid,
        UserRole.Manager or UserRole.Admin => current is OrderStatus.AwaitingPayment or OrderStatus.Paid or OrderStatus.InPreparation,
        _ => false
    };

    public static bool CanRequestPayment(UserRole role) =>
        role is UserRole.Customer or UserRole.Kiosk or UserRole.Attendant or UserRole.Manager;

    public static bool CanApplyManualDiscount(UserRole role) => role is UserRole.Manager or UserRole.Admin;
}

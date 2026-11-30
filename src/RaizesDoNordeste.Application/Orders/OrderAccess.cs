using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Orders;

public static class OrderAccess
{
    public static IQueryable<Order> VisibleTo(this IQueryable<Order> orders, ICurrentUser currentUser)
    {
        var role = currentUser.RequireRole();
        var userId = currentUser.RequireUserId();
        var unitId = currentUser.UnitId;
        return role switch
        {
            UserRole.Admin => orders,
            UserRole.Customer => orders.Where(order => order.CustomerId == userId),
            UserRole.Kiosk => orders.Where(order => order.CreatedByUserId == userId),
            _ => orders.Where(order => order.UnitId == unitId)
        };
    }

    public static async Task<Order> FindVisibleAsync(
        this IQueryable<Order> orders,
        ICurrentUser currentUser,
        Guid orderId,
        CancellationToken cancellationToken) =>
        await orders.VisibleTo(currentUser).FirstOrDefaultAsync(order => order.Id == orderId, cancellationToken)
        ?? throw OrderNotFound();

    public static DomainException OrderNotFound() => DomainException.NotFound(ErrorCodes.OrderNotFound, "Order not found.");

    public static bool CanSeePickupCode(Order order, ICurrentUser currentUser) =>
        currentUser.UserId.HasValue &&
        (order.CustomerId == currentUser.UserId || order.CreatedByUserId == currentUser.UserId || currentUser.Role == UserRole.Admin);

    public static string ReferenceOf(Guid orderId) => orderId.ToString("N")[^6..].ToUpperInvariant();
}

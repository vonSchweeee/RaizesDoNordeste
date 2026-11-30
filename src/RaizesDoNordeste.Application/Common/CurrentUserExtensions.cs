using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Common;

public static class CurrentUserExtensions
{
    public static Guid RequireUserId(this ICurrentUser currentUser) =>
        currentUser.UserId ?? throw DomainException.Unauthorized(ErrorCodes.Unauthenticated, "Authentication is required.");

    public static UserRole RequireRole(this ICurrentUser currentUser) =>
        currentUser.Role ?? throw DomainException.Unauthorized(ErrorCodes.Unauthenticated, "Authentication is required.");

    public static bool IsAdmin(this ICurrentUser currentUser) => currentUser.Role == UserRole.Admin;

    public static void EnsureUnitAccess(this ICurrentUser currentUser, Guid unitId)
    {
        if (!currentUser.CanAccessUnit(unitId))
        {
            throw DomainException.Forbidden(ErrorCodes.UnitScopeViolation, "You can only access data of your own unit.");
        }
    }

    public static bool CanAccessUnit(this ICurrentUser currentUser, Guid unitId)
    {
        var role = currentUser.RequireRole();
        if (role == UserRole.Admin)
        {
            return true;
        }

        return role.IsUnitBound() && currentUser.UnitId == unitId;
    }

    public static Guid? ScopedUnitId(this ICurrentUser currentUser, Guid? requestedUnitId)
    {
        var role = currentUser.RequireRole();
        if (role == UserRole.Admin)
        {
            return requestedUnitId;
        }

        if (requestedUnitId.HasValue && requestedUnitId != currentUser.UnitId)
        {
            throw DomainException.Forbidden(ErrorCodes.UnitScopeViolation, "You can only access data of your own unit.");
        }

        return currentUser.UnitId;
    }
}

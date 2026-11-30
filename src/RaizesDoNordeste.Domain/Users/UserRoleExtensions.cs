namespace RaizesDoNordeste.Domain.Users;

public static class UserRoleExtensions
{
    public static bool IsUnitBound(this UserRole role) =>
        role is UserRole.Kiosk or UserRole.Attendant or UserRole.Kitchen or UserRole.Manager;

    public static bool IsStaff(this UserRole role) => role is not UserRole.Customer;

    public static bool CanBeCreatedBy(this UserRole role, UserRole creator) => creator switch
    {
        UserRole.Admin => role is not UserRole.Customer,
        UserRole.Manager => role is UserRole.Attendant or UserRole.Kitchen or UserRole.Kiosk,
        _ => false
    };
}

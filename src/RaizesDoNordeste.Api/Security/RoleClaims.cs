using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Api.Security;

public static class RoleClaims
{
    private static readonly Dictionary<string, UserRole> Roles =
        Enum.GetValues<UserRole>().ToDictionary(role => role.ToUpperSnakeCase(), StringComparer.Ordinal);

    public static string ToClaimValue(this UserRole role) => role.ToUpperSnakeCase();

    public static bool TryParse(string? value, out UserRole role)
    {
        role = default;
        return value is not null && Roles.TryGetValue(value, out role);
    }

    public static TBuilder RequireRoles<TBuilder>(this TBuilder builder, params UserRole[] roles)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy.RequireRole(roles.Select(ToClaimValue)));

    public static TBuilder RequireAuthenticatedUser<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy.RequireAuthenticatedUser());
}

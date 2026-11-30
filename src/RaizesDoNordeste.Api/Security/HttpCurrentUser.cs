using RaizesDoNordeste.Api.Hosting;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Domain.Users;
using RaizesDoNordeste.Infrastructure.Security;

namespace RaizesDoNordeste.Api.Security;

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private HttpContext? Context => accessor.HttpContext;

    public Guid? UserId => Guid.TryParse(Context?.User.FindFirst(AppClaimTypes.Subject)?.Value, out var id) ? id : null;

    public UserRole? Role => RoleClaims.TryParse(Context?.User.FindFirst(AppClaimTypes.Role)?.Value, out var role) ? role : null;

    public Guid? UnitId => Guid.TryParse(Context?.User.FindFirst(AppClaimTypes.UnitId)?.Value, out var id) ? id : null;

    public string? IpAddress => Context?.Connection.RemoteIpAddress?.ToString();

    public string? CorrelationId => Context is null ? null : CorrelationIdMiddleware.Get(Context);
}

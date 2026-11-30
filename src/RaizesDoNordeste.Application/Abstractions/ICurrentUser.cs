using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Abstractions;

public interface ICurrentUser
{
    Guid? UserId { get; }

    UserRole? Role { get; }

    Guid? UnitId { get; }

    string? IpAddress { get; }

    string? CorrelationId { get; }

    bool IsAuthenticated => UserId.HasValue;
}

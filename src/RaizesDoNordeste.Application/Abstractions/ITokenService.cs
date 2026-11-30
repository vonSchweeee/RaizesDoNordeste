using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Abstractions;

public interface ITokenService
{
    AccessToken CreateAccessToken(User user);
}

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

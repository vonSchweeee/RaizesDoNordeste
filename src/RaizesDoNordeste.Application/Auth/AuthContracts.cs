using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Auth;

public sealed record RegisterCustomerRequest(
    string FullName,
    string Email,
    string Password,
    string? Phone,
    DateOnly? BirthDate,
    bool AcceptTerms,
    bool LoyaltyConsent,
    bool MarketingConsent);

public sealed record LoginRequest(string Email, string Password);

public sealed record LoginResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt, UserSummaryResponse User);

public sealed record UserSummaryResponse(Guid Id, string Email, string FullName, UserRole Role, Guid? UnitId);

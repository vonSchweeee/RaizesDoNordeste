using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Privacy;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Auth;

public sealed class AuthService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ICurrentUser currentUser,
    AuditTrail auditTrail,
    IOptions<PrivacyOptions> privacyOptions,
    TimeProvider timeProvider)
{
    public async Task<UserSummaryResponse> RegisterAsync(RegisterCustomerRequest request, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(user => user.Email == email, cancellationToken))
        {
            throw EmailAlreadyRegistered();
        }

        var now = timeProvider.GetUtcNow();
        var policyVersion = privacyOptions.Value.PolicyVersion;
        var customer = new User(
            email,
            passwordHasher.Hash(request.Password),
            UserRole.Customer,
            null,
            request.FullName,
            request.Phone,
            request.BirthDate,
            now);

        customer.ApplyConsent(ConsentPurpose.LoyaltyProgram, request.LoyaltyConsent);
        customer.ApplyConsent(ConsentPurpose.MarketingCampaigns, request.MarketingConsent);
        db.Users.Add(customer);
        db.Consents.Add(new Consent(customer.Id, ConsentPurpose.TermsOfService, true, policyVersion, currentUser.IpAddress, now));
        db.Consents.Add(new Consent(customer.Id, ConsentPurpose.LoyaltyProgram, request.LoyaltyConsent, policyVersion, currentUser.IpAddress, now));
        db.Consents.Add(new Consent(customer.Id, ConsentPurpose.MarketingCampaigns, request.MarketingConsent, policyVersion, currentUser.IpAddress, now));

        var account = new LoyaltyAccount(customer.Id, now);
        db.LoyaltyAccounts.Add(account);
        if (request.LoyaltyConsent && account.GrantWelcomeBonus(now) is { } welcomeBonus)
        {
            db.LoyaltyTransactions.Add(welcomeBonus);
        }

        auditTrail.Record(
            AuditAction.UserCreated,
            nameof(User),
            customer.Id.ToString(),
            details: new
            {
                role = UserRole.Customer,
                loyaltyConsent = request.LoyaltyConsent,
                marketingConsent = request.MarketingConsent,
                policyVersion
            },
            actorUserId: customer.Id,
            actorRole: UserRole.Customer);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (db.IsUniqueViolation(exception))
        {
            throw EmailAlreadyRegistered();
        }

        return ToSummary(customer);
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(request.Email);
        var user = await db.Users.FirstOrDefaultAsync(candidate => candidate.Email == email, cancellationToken);

        var check = PasswordCheck.Failed;
        if (user is null)
        {
            passwordHasher.Hash(request.Password);
        }
        else
        {
            check = passwordHasher.Verify(user.PasswordHash, request.Password);
        }

        if (user is null || check == PasswordCheck.Failed || !user.CanAuthenticate)
        {
            auditTrail.Record(
                AuditAction.LoginFailed,
                nameof(User),
                user?.Id.ToString() ?? "unknown",
                user?.UnitId,
                details: new { reason = user is null ? "UNKNOWN_ACCOUNT" : check == PasswordCheck.Failed ? "WRONG_PASSWORD" : "ACCOUNT_DISABLED" },
                actorUserId: user?.Id,
                actorRole: user?.Role);
            await db.SaveChangesAsync(cancellationToken);
            throw DomainException.Unauthorized(ErrorCodes.InvalidCredentials, "Invalid e-mail or password.");
        }

        if (check == PasswordCheck.SuccessRehashNeeded)
        {
            user.ChangePasswordHash(passwordHasher.Hash(request.Password));
        }

        auditTrail.Record(
            AuditAction.LoginSucceeded,
            nameof(User),
            user.Id.ToString(),
            user.UnitId,
            actorUserId: user.Id,
            actorRole: user.Role);
        await db.SaveChangesAsync(cancellationToken);

        var token = tokenService.CreateAccessToken(user);
        return new LoginResponse(token.Token, "Bearer", token.ExpiresAt, ToSummary(user));
    }

    public async Task<UserSummaryResponse> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken)
            ?? throw DomainException.Unauthorized(ErrorCodes.Unauthenticated, "The authenticated user no longer exists.");
        return ToSummary(user);
    }

    public static UserSummaryResponse ToSummary(User user) => new(user.Id, user.Email, user.FullName, user.Role, user.UnitId);

    private static DomainException EmailAlreadyRegistered() =>
        DomainException.Conflict(ErrorCodes.EmailAlreadyRegistered, "This e-mail is already registered.");
}

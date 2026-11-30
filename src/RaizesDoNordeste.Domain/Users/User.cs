using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Privacy;

namespace RaizesDoNordeste.Domain.Users;

public sealed class User
{
    public const string AnonymizedName = "Anonymized Customer";

    private User()
    {
    }

    public User(
        string email,
        string passwordHash,
        UserRole role,
        Guid? unitId,
        string fullName,
        string? phone,
        DateOnly? birthDate,
        DateTimeOffset now,
        Guid? id = null)
    {
        if (role.IsUnitBound() && unitId is null)
        {
            throw DomainException.Validation(ErrorCodes.UnitRequiredForRole, $"Role {role.ToUpperSnakeCase()} requires a unit.");
        }

        Id = id ?? EntityId.New();
        Email = NormalizeEmail(email);
        PasswordHash = passwordHash;
        Role = role;
        UnitId = role.IsUnitBound() ? unitId : null;
        FullName = fullName.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        BirthDate = birthDate;
        IsActive = true;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public UserRole Role { get; private set; }

    public Guid? UnitId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public string? Phone { get; private set; }

    public DateOnly? BirthDate { get; private set; }

    public bool HasLoyaltyConsent { get; private set; }

    public bool HasMarketingConsent { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? AnonymizedAt { get; private set; }

    public bool IsAnonymized => AnonymizedAt.HasValue;

    public bool CanAuthenticate => IsActive && !IsAnonymized;

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public void UpdateProfile(string fullName, string? phone, DateOnly? birthDate)
    {
        FullName = fullName.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        BirthDate = birthDate;
    }

    public void ChangePasswordHash(string passwordHash) => PasswordHash = passwordHash;

    public void SetActive(bool isActive) => IsActive = isActive;

    public void ApplyConsent(ConsentPurpose purpose, bool granted)
    {
        switch (purpose)
        {
            case ConsentPurpose.LoyaltyProgram:
                HasLoyaltyConsent = granted;
                break;
            case ConsentPurpose.MarketingCampaigns:
                HasMarketingConsent = granted;
                break;
            case ConsentPurpose.TermsOfService:
                break;
        }
    }

    public int? AgeOn(DateOnly referenceDate) => BirthDate.HasValue ? AgeCalculator.AgeOn(BirthDate.Value, referenceDate) : null;

    public bool Anonymize(string unusablePasswordHash, DateTimeOffset now)
    {
        if (IsAnonymized)
        {
            return false;
        }

        Email = $"anonymized-{Id:N}@anonymized.invalid";
        FullName = AnonymizedName;
        Phone = null;
        BirthDate = null;
        PasswordHash = unusablePasswordHash;
        HasLoyaltyConsent = false;
        HasMarketingConsent = false;
        IsActive = false;
        AnonymizedAt = now;
        return true;
    }
}

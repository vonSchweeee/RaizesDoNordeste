namespace RaizesDoNordeste.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "raizes-do-nordeste";

    public string Audience { get; set; } = "raizes-do-nordeste-clients";

    public string SigningKey { get; set; } = string.Empty;

    public int ExpirationMinutes { get; set; } = 60;
}

public sealed class DataProtectionOptions
{
    public const string SectionName = "PersonalData";

    public string EncryptionKey { get; set; } = string.Empty;
}

public static class AppClaimTypes
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string UnitId = "unit_id";
}

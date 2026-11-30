using System.Security.Cryptography;

namespace RaizesDoNordeste.Domain.Orders;

public static class PickupCode
{
    public const int Length = 6;

    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Generate() => RandomNumberGenerator.GetString(Alphabet, Length);

    public static bool Matches(string expected, string? informed) =>
        informed is not null && string.Equals(expected, informed.Trim(), StringComparison.OrdinalIgnoreCase);
}

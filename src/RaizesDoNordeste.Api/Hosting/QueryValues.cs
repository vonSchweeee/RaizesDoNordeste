using System.Diagnostics.CodeAnalysis;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Api.Hosting;

public static class QueryValues
{
    public static TEnum? ParseEnum<TEnum>(string? value, string field) where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (TryParseEnum<TEnum>(value, out var parsed))
        {
            return parsed;
        }

        var allowed = string.Join(", ", Enum.GetValues<TEnum>().Select(candidate => candidate.ToUpperSnakeCase()));
        throw Errors.InvalidField(field, $"Invalid value '{Truncate(value)}'. Allowed values: {allowed}.");
    }

    private static bool TryParseEnum<TEnum>(string value, [NotNullWhen(true)] out TEnum? parsed) where TEnum : struct, Enum
    {
        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (string.Equals(candidate.ToUpperSnakeCase(), value.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                parsed = candidate;
                return true;
            }
        }

        parsed = null;
        return false;
    }

    private static string Truncate(string value) => value.Length > 40 ? value[..40] : value;
}

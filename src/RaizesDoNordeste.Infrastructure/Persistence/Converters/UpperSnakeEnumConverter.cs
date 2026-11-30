using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Infrastructure.Persistence.Converters;

public sealed class UpperSnakeEnumConverter<TEnum>() : ValueConverter<TEnum, string>(
    value => ToDatabase(value),
    value => FromDatabase(value))
    where TEnum : struct, Enum
{
    private static readonly Dictionary<TEnum, string> ToText = Enum.GetValues<TEnum>().ToDictionary(value => value, value => value.ToUpperSnakeCase());
    private static readonly Dictionary<string, TEnum> FromText = ToText.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    public static string ToDatabase(TEnum value) => ToText[value];

    public static TEnum FromDatabase(string value) => FromText[value];
}

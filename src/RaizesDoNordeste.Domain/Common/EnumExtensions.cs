using System.Text;

namespace RaizesDoNordeste.Domain.Common;

public static class EnumExtensions
{
    public static string ToUpperSnakeCase<TEnum>(this TEnum value) where TEnum : struct, Enum => ToUpperSnakeCase(value.ToString());

    public static string ToUpperSnakeCase(string name)
    {
        var builder = new StringBuilder(name.Length + 8);
        for (var index = 0; index < name.Length; index++)
        {
            var character = name[index];
            if (index > 0 && char.IsUpper(character) && !char.IsUpper(name[index - 1]))
            {
                builder.Append('_');
            }

            builder.Append(char.ToUpperInvariant(character));
        }

        return builder.ToString();
    }
}

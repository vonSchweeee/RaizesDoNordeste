using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RaizesDoNordeste.Application.Common;

public static class Fingerprint
{
    public static string Of<T>(T value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
}

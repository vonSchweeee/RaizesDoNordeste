using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using RaizesDoNordeste.Application.Abstractions;

namespace RaizesDoNordeste.Infrastructure.Payments;

public sealed class HmacWebhookSignatureVerifier(IOptions<PaymentGatewayOptions> options, TimeProvider timeProvider)
    : IWebhookSignatureVerifier
{
    public bool IsValid(string? signatureHeader, string rawBody)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || string.IsNullOrEmpty(options.Value.WebhookSecret))
        {
            return false;
        }

        string? timestamp = null;
        string? signature = null;
        foreach (var part in signatureHeader.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = part.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var name = part[..separator];
            var value = part[(separator + 1)..];
            if (name == "t")
            {
                timestamp = value;
            }
            else if (name == "v1")
            {
                signature = value;
            }
        }

        if (timestamp is null || signature is null || !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var unixSeconds))
        {
            return false;
        }

        var age = Math.Abs(timeProvider.GetUtcNow().ToUnixTimeSeconds() - unixSeconds);
        if (age > options.Value.WebhookToleranceSeconds)
        {
            return false;
        }

        byte[] provided;
        try
        {
            provided = Convert.FromHexString(signature);
        }
        catch (FormatException)
        {
            return false;
        }

        var expected = Compute(options.Value.WebhookSecret, timestamp, rawBody);
        return CryptographicOperations.FixedTimeEquals(expected, provided);
    }

    public static byte[] Compute(string secret, string timestamp, string rawBody) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{rawBody}"));

    public static string CreateHeader(string secret, DateTimeOffset instant, string rawBody)
    {
        var timestamp = instant.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        return $"t={timestamp},v1={Convert.ToHexStringLower(Compute(secret, timestamp, rawBody))}";
    }
}

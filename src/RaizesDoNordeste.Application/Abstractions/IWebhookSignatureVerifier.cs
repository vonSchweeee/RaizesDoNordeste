namespace RaizesDoNordeste.Application.Abstractions;

public interface IWebhookSignatureVerifier
{
    bool IsValid(string? signatureHeader, string rawBody);
}

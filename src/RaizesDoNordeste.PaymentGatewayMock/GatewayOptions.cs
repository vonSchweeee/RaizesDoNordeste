namespace RaizesDoNordeste.PaymentGatewayMock;

public sealed class GatewayOptions
{
    public const string SectionName = "Gateway";

    public string ApiKey { get; set; } = string.Empty;

    public string WebhookUrl { get; set; } = string.Empty;

    public string WebhookSecret { get; set; } = string.Empty;

    public int PixConfirmationDelaySeconds { get; set; } = 3;

    public bool SendWebhooksForCardPayments { get; set; } = true;

    public int WebhookMaxAttempts { get; set; } = 5;

    public int WebhookTimeoutSeconds { get; set; } = 5;
}

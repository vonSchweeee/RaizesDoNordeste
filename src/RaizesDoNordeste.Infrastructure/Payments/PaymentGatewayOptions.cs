namespace RaizesDoNordeste.Infrastructure.Payments;

public sealed class PaymentGatewayOptions
{
    public const string SectionName = "PaymentGateway";

    public string BaseUrl { get; set; } = "http://localhost:8081";

    public string ApiKey { get; set; } = string.Empty;

    public string WebhookSecret { get; set; } = string.Empty;

    public int WebhookToleranceSeconds { get; set; } = 300;

    public int AttemptTimeoutSeconds { get; set; } = 3;

    public int TotalTimeoutSeconds { get; set; } = 10;

    public int MaxRetryAttempts { get; set; } = 2;
}

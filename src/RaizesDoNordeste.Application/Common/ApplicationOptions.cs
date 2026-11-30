namespace RaizesDoNordeste.Application.Common;

public sealed class PrivacyOptions
{
    public const string SectionName = "Privacy";

    public string PolicyVersion { get; set; } = "2026.1";

    public int AudienceMinimumBucketSize { get; set; } = 5;
}

public sealed class ReportingOptions
{
    public const string SectionName = "Reporting";

    public string TimeZoneId { get; set; } = "America/Recife";

    public int MaximumPeriodDays { get; set; } = 366;

    public int DefaultPeriodDays { get; set; } = 30;
}

public sealed class OrderOptions
{
    public const string SectionName = "Orders";

    public int PaymentExpirationMinutes { get; set; } = 15;

    public int PendingPaymentExpirationMinutes { get; set; } = 30;

    public int ReconciliationDelaySeconds { get; set; } = 60;

    public int PendingPaymentFailureMinutes { get; set; } = 10;

    public int BatchSize { get; set; } = 50;
}

public sealed class MenuOptions
{
    public const string SectionName = "Menu";

    public int CacheSeconds { get; set; } = 30;
}

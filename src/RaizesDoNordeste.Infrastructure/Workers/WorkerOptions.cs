namespace RaizesDoNordeste.Infrastructure.Workers;

public sealed class WorkerOptions
{
    public const string SectionName = "Workers";

    public bool Enabled { get; set; } = true;

    public int ReconciliationIntervalSeconds { get; set; } = 30;

    public int ExpirationIntervalSeconds { get; set; } = 60;
}

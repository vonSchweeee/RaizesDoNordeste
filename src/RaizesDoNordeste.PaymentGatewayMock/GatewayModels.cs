namespace RaizesDoNordeste.PaymentGatewayMock;

public enum GatewayMethod
{
    Pix,
    CreditCard,
    DebitCard
}

public enum GatewayStatus
{
    Pending,
    Approved,
    Declined,
    Refunded
}

public enum SimulationMode
{
    Normal,
    Unavailable,
    Slow,
    DropWebhooks
}

public sealed record CreatePaymentBody(Guid? Reference, decimal? Amount, GatewayMethod? Method, string? CardToken);

public sealed record PaymentBody(
    string Id,
    Guid Reference,
    GatewayStatus Status,
    decimal Amount,
    GatewayMethod Method,
    string? DeclineReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record WebhookBody(
    string EventId,
    string Type,
    string PaymentId,
    Guid Reference,
    decimal Amount,
    string? DeclineReason,
    DateTimeOffset OccurredAt);

public sealed record SimulationBody(SimulationMode? Mode, int? LatencyMilliseconds);

public sealed record SimulationStatusBody(SimulationMode Mode, int LatencyMilliseconds);

public sealed record GatewayErrorBody(string Error, string Message);

public sealed class GatewayPayment
{
    public required string Id { get; init; }

    public required Guid Reference { get; init; }

    public required decimal Amount { get; init; }

    public required GatewayMethod Method { get; init; }

    public required string IdempotencyKey { get; init; }

    public GatewayStatus Status { get; set; }

    public string? DeclineReason { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset UpdatedAt { get; set; }

    public PaymentBody ToBody() => new(Id, Reference, Status, Amount, Method, DeclineReason, CreatedAt, UpdatedAt);
}

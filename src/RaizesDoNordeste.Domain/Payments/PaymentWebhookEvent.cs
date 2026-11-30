using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Payments;

public sealed class PaymentWebhookEvent
{
    private PaymentWebhookEvent()
    {
    }

    public PaymentWebhookEvent(string eventId, Guid? paymentId, string type, string payload, DateTimeOffset receivedAt)
    {
        Id = EntityId.New();
        EventId = eventId;
        PaymentId = paymentId;
        Type = type;
        Payload = payload;
        ReceivedAt = receivedAt;
    }

    public Guid Id { get; private set; }

    public string EventId { get; private set; } = string.Empty;

    public Guid? PaymentId { get; private set; }

    public string Type { get; private set; } = string.Empty;

    public string Payload { get; private set; } = string.Empty;

    public DateTimeOffset ReceivedAt { get; private set; }
}

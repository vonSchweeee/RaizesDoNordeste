using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Domain.Privacy;

public sealed class Consent
{
    private Consent()
    {
    }

    public Consent(Guid userId, ConsentPurpose purpose, bool granted, string policyVersion, string? ipAddress, DateTimeOffset recordedAt)
    {
        Id = EntityId.New();
        UserId = userId;
        Purpose = purpose;
        Granted = granted;
        PolicyVersion = policyVersion;
        IpAddress = ipAddress;
        RecordedAt = recordedAt;
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public ConsentPurpose Purpose { get; private set; }

    public bool Granted { get; private set; }

    public string PolicyVersion { get; private set; } = string.Empty;

    public string? IpAddress { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public void ClearIpAddress() => IpAddress = null;
}

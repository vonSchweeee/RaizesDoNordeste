using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Domain.Auditing;

public sealed class AuditLog
{
    private AuditLog()
    {
    }

    public AuditLog(
        AuditAction action,
        string entityType,
        string entityId,
        Guid? actorUserId,
        UserRole? actorRole,
        Guid? unitId,
        string? reason,
        string? details,
        string? ipAddress,
        string? correlationId,
        DateTimeOffset occurredAt)
    {
        Id = Common.EntityId.New();
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        ActorUserId = actorUserId;
        ActorRole = actorRole;
        UnitId = unitId;
        Reason = reason;
        Details = details;
        IpAddress = ipAddress;
        CorrelationId = correlationId;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public UserRole? ActorRole { get; private set; }

    public AuditAction Action { get; private set; }

    public string EntityType { get; private set; } = string.Empty;

    public string EntityId { get; private set; } = string.Empty;

    public Guid? UnitId { get; private set; }

    public string? Reason { get; private set; }

    public string? Details { get; private set; }

    public string? IpAddress { get; private set; }

    public string? CorrelationId { get; private set; }
}

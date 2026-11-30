using System.Text.Json;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Auditing;

public sealed class AuditTrail(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{
    public void Record(
        AuditAction action,
        string entityType,
        string entityId,
        Guid? unitId = null,
        string? reason = null,
        object? details = null,
        Guid? actorUserId = null,
        UserRole? actorRole = null)
    {
        db.AuditLogs.Add(new AuditLog(
            action,
            entityType,
            entityId,
            actorUserId ?? currentUser.UserId,
            actorUserId.HasValue ? actorRole : currentUser.Role,
            unitId,
            reason,
            details is null ? null : JsonSerializer.Serialize(details, JsonDefaults.Api),
            currentUser.IpAddress,
            currentUser.CorrelationId,
            timeProvider.GetUtcNow()));
    }
}

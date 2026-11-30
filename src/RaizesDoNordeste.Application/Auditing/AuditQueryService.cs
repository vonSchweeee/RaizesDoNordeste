using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Auditing;

public sealed record AuditLogQuery(
    DateTimeOffset? From,
    DateTimeOffset? To,
    AuditAction? Action,
    string? EntityType,
    string? EntityId,
    Guid? UnitId,
    Guid? ActorUserId,
    int? Page,
    int? PageSize)
{
    public PagedRequest Paging => new(Page, PageSize);
}

public sealed record AuditLogResponse(
    Guid Id,
    DateTimeOffset OccurredAt,
    AuditAction Action,
    string EntityType,
    string EntityId,
    Guid? ActorUserId,
    UserRole? ActorRole,
    Guid? UnitId,
    string? Reason,
    JsonElement? Details,
    string? IpAddress,
    string? CorrelationId);

public sealed class AuditQueryService(IAppDbContext db)
{
    public async Task<PagedResponse<AuditLogResponse>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        var logs = db.AuditLogs.AsNoTracking();
        if (query.From.HasValue)
        {
            logs = logs.Where(log => log.OccurredAt >= query.From);
        }

        if (query.To.HasValue)
        {
            logs = logs.Where(log => log.OccurredAt <= query.To);
        }

        if (query.Action.HasValue)
        {
            logs = logs.Where(log => log.Action == query.Action);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            logs = logs.Where(log => log.EntityType == query.EntityType);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityId))
        {
            logs = logs.Where(log => log.EntityId == query.EntityId);
        }

        if (query.UnitId.HasValue)
        {
            logs = logs.Where(log => log.UnitId == query.UnitId);
        }

        if (query.ActorUserId.HasValue)
        {
            logs = logs.Where(log => log.ActorUserId == query.ActorUserId);
        }

        var page = await logs
            .OrderByDescending(log => log.OccurredAt)
            .ThenByDescending(log => log.Id)
            .ToPagedResponseAsync(query.Paging, cancellationToken);

        return new PagedResponse<AuditLogResponse>(
            page.Items.Select(ToResponse).ToList(),
            page.Page,
            page.PageSize,
            page.TotalCount);
    }

    private static AuditLogResponse ToResponse(AuditLog log) => new(
        log.Id,
        log.OccurredAt,
        log.Action,
        log.EntityType,
        log.EntityId,
        log.ActorUserId,
        log.ActorRole,
        log.UnitId,
        log.Reason,
        ParseDetails(log.Details),
        log.IpAddress,
        log.CorrelationId);

    private static JsonElement? ParseDetails(string? details)
    {
        if (string.IsNullOrWhiteSpace(details))
        {
            return null;
        }

        using var document = JsonDocument.Parse(details);
        return document.RootElement.Clone();
    }
}

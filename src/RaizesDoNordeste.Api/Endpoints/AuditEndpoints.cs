using RaizesDoNordeste.Api.Hosting;
using RaizesDoNordeste.Api.Security;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Api.Endpoints;

public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/audit-logs", async (
                DateTimeOffset? from,
                DateTimeOffset? to,
                string? action,
                string? entityType,
                string? entityId,
                Guid? unitId,
                Guid? actorUserId,
                int? page,
                int? pageSize,
                AuditQueryService service,
                CancellationToken cancellationToken) =>
            {
                var query = new AuditLogQuery(from, to, QueryValues.ParseEnum<AuditAction>(action, "action"), entityType, entityId, unitId, actorUserId, page, pageSize);
                return TypedResults.Ok(await service.ListAsync(query, cancellationToken));
            })
            .RequireRoles(UserRole.Admin)
            .WithTags("Audit")
            .WithName("ListAuditLogs")
            .WithSummary("Search the audit trail")
            .WithDescription("Append-only log of sensitive operations: logins, price changes, stock adjustments, cancellations, discounts, payments, consent changes and personal data access.");

        return routes;
    }
}

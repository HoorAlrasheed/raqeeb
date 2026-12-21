using Microsoft.EntityFrameworkCore;
using Raqeeb.Api.Data;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Infrastructure;
using Raqeeb.Api.Models;

namespace Raqeeb.Api.Services;

/// <summary>
/// Writes and reads the audit trail. Writing only stages the entry: it is saved by the same
/// SaveChanges as the business change, so the change and its audit entry succeed or fail together.
/// </summary>
public sealed class AuditService(RaqeebDbContext db, ICurrentUser currentUser, TimeProvider clock)
{
    public void Record(string action, string entityType, object entityId, string? details = null,
        string? actorId = null, string? actorEmail = null)
    {
        var signedIn = currentUser.IsAuthenticated;

        db.AuditLogs.Add(new AuditLog
        {
            Timestamp = clock.GetUtcNow().UtcDateTime,
            ActorId = actorId ?? (signedIn ? currentUser.Id : null),
            ActorEmail = actorEmail ?? (signedIn ? currentUser.Email : null),
            Action = action,
            EntityType = entityType,
            EntityId = entityId.ToString()!,
            Details = details,
            CorrelationId = currentUser.CorrelationId
        });
    }

    public async Task<PagedResponse<AuditLogResponse>> ListAsync(AuditQuery query, CancellationToken ct)
    {
        var logs = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Action)) logs = logs.Where(l => l.Action == query.Action);
        if (!string.IsNullOrWhiteSpace(query.EntityType)) logs = logs.Where(l => l.EntityType == query.EntityType);
        if (!string.IsNullOrWhiteSpace(query.EntityId)) logs = logs.Where(l => l.EntityId == query.EntityId);
        if (!string.IsNullOrWhiteSpace(query.ActorId)) logs = logs.Where(l => l.ActorId == query.ActorId);
        if (query.From is { } from) logs = logs.Where(l => l.Timestamp >= from.ToUniversalTime());
        if (query.To is { } to) logs = logs.Where(l => l.Timestamp <= to.ToUniversalTime());

        var total = await logs.CountAsync(ct);
        var items = await logs
            .OrderByDescending(l => l.Id)
            .Skip(query.Skip).Take(query.PageSize)
            .Select(l => ToResponse(l))
            .ToListAsync(ct);

        return new PagedResponse<AuditLogResponse>(items, query.Page, query.PageSize, total);
    }

    internal static AuditLogResponse ToResponse(AuditLog l) =>
        new(l.Id, l.Timestamp, l.ActorId, l.ActorEmail, l.Action, l.EntityType, l.EntityId, l.Details, l.CorrelationId);
}

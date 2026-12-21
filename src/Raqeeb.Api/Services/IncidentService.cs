using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raqeeb.Api.Data;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Infrastructure;
using Raqeeb.Api.Models;
using Raqeeb.Api.Options;

namespace Raqeeb.Api.Services;

/// <summary>
/// Reports of AI tools behaving badly. Serious reports suspend the tool automatically,
/// and every report gets a deadline based on its severity.
/// </summary>
public sealed class IncidentService(
    RaqeebDbContext db,
    ToolService tools,
    AuditService audit,
    ICurrentUser currentUser,
    IOptions<GovernanceOptions> governance,
    IOptions<IncidentSlaOptions> sla,
    TimeProvider clock)
{
    private const string Entity = "Incident";

    internal static readonly Expression<Func<Incident, IncidentResponse>> Projection = i => new IncidentResponse(
        i.Id, i.AiToolId, i.AiTool.Name, i.Severity, i.Category, i.Description, i.Status,
        i.ReportedBy.FullName, i.CreatedAt, i.DueAt, i.IsOverdue, i.ResolvedAt, i.ResolutionNotes, false);

    public async Task<IncidentResponse> ReportAsync(int toolId, ReportIncidentRequest request, CancellationToken ct)
    {
        var tool = await tools.VisibleTools().SingleOrDefaultAsync(t => t.Id == toolId, ct)
            ?? throw ToolService.ToolNotFound(toolId);

        if (tool.Status is not (ToolStatus.Approved or ToolStatus.Suspended))
        {
            throw new ConflictException($"Incidents can only be reported on tools in use; this one is {tool.Status}.");
        }

        var now = Now;
        var severity = request.Severity!.Value;
        var incident = new Incident
        {
            AiToolId = toolId,
            ReportedById = currentUser.Id,
            Severity = severity,
            Category = request.Category!.Value,
            Description = request.Description.Trim(),
            CreatedAt = now,
            DueAt = now + sla.Value.ResponseTimeFor(severity)
        };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        db.Incidents.Add(incident);
        await db.SaveChangesAsync(ct);
        audit.Record(AuditActions.IncidentReported, Entity, incident.Id, $"{severity} {incident.Category} on tool {toolId}");

        var suspended = tool.Status == ToolStatus.Approved && await ShouldSuspendAsync(toolId, severity, ct);
        if (suspended)
        {
            tool.Status = ToolStatus.Suspended;
            tool.Touch();
            audit.Record(AuditActions.ToolSuspended, "AiTool", toolId, $"Automatically suspended after incident {incident.Id} ({severity}).");
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var response = await db.Incidents.AsNoTracking().Where(i => i.Id == incident.Id).Select(Projection).SingleAsync(ct);
        return response with { SuspendedTool = suspended };
    }

    public async Task<PagedResponse<IncidentResponse>> ListAsync(IncidentQuery query, CancellationToken ct)
    {
        var incidents = db.Incidents.AsNoTracking().AsQueryable();

        if (query.Status is { } status) incidents = incidents.Where(i => i.Status == status);
        if (query.Severity is { } severity) incidents = incidents.Where(i => i.Severity == severity);
        if (query.ToolId is { } toolId) incidents = incidents.Where(i => i.AiToolId == toolId);
        if (query.Overdue is { } overdue) incidents = incidents.Where(i => i.IsOverdue == overdue);

        var total = await incidents.CountAsync(ct);
        var items = await incidents
            .OrderByDescending(i => i.Id)
            .Skip(query.Skip).Take(query.PageSize)
            .Select(Projection)
            .ToListAsync(ct);

        return new PagedResponse<IncidentResponse>(items, query.Page, query.PageSize, total);
    }

    public async Task<IncidentResponse> ResolveAsync(int id, ResolveIncidentRequest request, CancellationToken ct)
    {
        var incident = await db.Incidents.SingleOrDefaultAsync(i => i.Id == id, ct)
            ?? throw new NotFoundException($"Incident {id} was not found.");

        if (incident.Status == IncidentStatus.Resolved)
        {
            throw new ConflictException("This incident is already resolved.");
        }

        incident.Status = IncidentStatus.Resolved;
        incident.ResolvedAt = Now;
        incident.ResolvedById = currentUser.Id;
        incident.ResolutionNotes = request.Notes.Trim();
        audit.Record(AuditActions.IncidentResolved, Entity, incident.Id);

        await db.SaveChangesAsync(ct);
        return await db.Incidents.AsNoTracking().Where(i => i.Id == id).Select(Projection).SingleAsync(ct);
    }

    /// <summary>
    /// Flags every open incident whose deadline has passed and records it in the audit trail.
    /// Called on a schedule by the background monitor. Returns how many incidents were flagged.
    /// </summary>
    public async Task<int> FlagOverdueAsync(DateTime now, CancellationToken ct)
    {
        var overdue = await db.Incidents
            .Where(i => i.Status == IncidentStatus.Open && !i.IsOverdue && i.DueAt <= now)
            .ToListAsync(ct);

        foreach (var incident in overdue)
        {
            incident.IsOverdue = true;
            audit.Record(AuditActions.IncidentOverdue, Entity, incident.Id,
                $"{incident.Severity} incident passed its deadline of {incident.DueAt:u}.", actorId: "system", actorEmail: "system");
        }

        await db.SaveChangesAsync(ct);
        return overdue.Count;
    }

    /// <summary>A critical incident suspends a tool at once; high ones do when enough of them are open.</summary>
    private async Task<bool> ShouldSuspendAsync(int toolId, IncidentSeverity severity, CancellationToken ct)
    {
        if (severity == IncidentSeverity.Critical) return true;
        if (severity != IncidentSeverity.High) return false;

        var openHigh = await db.Incidents.CountAsync(i => i.AiToolId == toolId
            && i.Status == IncidentStatus.Open && i.Severity == IncidentSeverity.High, ct);

        return openHigh >= governance.Value.HighIncidentsToSuspend;
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
}

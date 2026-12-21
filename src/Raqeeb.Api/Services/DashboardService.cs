using Microsoft.EntityFrameworkCore;
using Raqeeb.Api.Data;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;

namespace Raqeeb.Api.Services;

/// <summary>One-call overview of AI use across the organization, for leadership and audit.</summary>
public sealed class DashboardService(RaqeebDbContext db, TimeProvider clock)
{
    public async Task<DashboardResponse> GetAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);

        var byStatus = await db.AiTools.GroupBy(t => t.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

        var approvedByRisk = await db.AiTools.Where(t => t.Status == ToolStatus.Approved && t.RiskLevel != null)
            .GroupBy(t => t.RiskLevel!.Value)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

        var openBySeverity = await db.Incidents.Where(i => i.Status == IncidentStatus.Open)
            .GroupBy(i => i.Severity)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

        var overdue = await db.Incidents.CountAsync(i => i.Status == IncidentStatus.Open && i.IsOverdue, ct);

        var activeKeys = await db.ApiKeys.CountAsync(k => k.RevokedAt == null
            && (k.ExpiresAt == null || k.ExpiresAt > now) && k.AiTool.Status == ToolStatus.Approved, ct);

        var callsToday = await db.UsageRecords.Where(u => u.Day == today).SumAsync(u => (int?)u.Count, ct) ?? 0;

        // Every enum value appears, even at zero, so charts built on this never miss a category.
        return new DashboardResponse(
            Enum.GetValues<ToolStatus>().ToDictionary(s => s.ToString(), s => byStatus.FirstOrDefault(x => x.Key == s)?.Count ?? 0),
            Enum.GetValues<RiskLevel>().ToDictionary(r => r.ToString(), r => approvedByRisk.FirstOrDefault(x => x.Key == r)?.Count ?? 0),
            Enum.GetValues<IncidentSeverity>().ToDictionary(s => s.ToString(), s => openBySeverity.FirstOrDefault(x => x.Key == s)?.Count ?? 0),
            overdue, activeKeys, callsToday, now);
    }
}

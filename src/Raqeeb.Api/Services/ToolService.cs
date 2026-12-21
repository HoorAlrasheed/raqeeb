using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raqeeb.Api.Data;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Infrastructure;
using Raqeeb.Api.Models;
using Raqeeb.Api.Options;

namespace Raqeeb.Api.Services;

/// <summary>The governance workflow of an AI tool: request, assessment, review, suspension and reinstatement.</summary>
public sealed class ToolService(
    RaqeebDbContext db,
    AuditService audit,
    ICurrentUser currentUser,
    IOptions<GovernanceOptions> governance,
    TimeProvider clock)
{
    private const string Entity = "AiTool";

    public async Task<ToolDetailResponse> RequestAsync(RequestToolRequest request, CancellationToken ct)
    {
        var departmentId = currentUser.DepartmentId
            ?? throw new ForbiddenException("You must belong to a department to request a tool for it.");

        var tool = new AiTool
        {
            Name = request.Name.Trim(),
            Vendor = request.Vendor.Trim(),
            Purpose = request.Purpose.Trim(),
            ProcessesPersonalData = request.ProcessesPersonalData,
            DepartmentId = departmentId,
            RequestedById = currentUser.Id,
            CreatedAt = Now
        };

        // The tool needs its database ID before the audit entry can point to it,
        // so both saves run in one transaction: either both are kept or neither is.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        db.AiTools.Add(tool);
        await db.SaveChangesAsync(ct);

        audit.Record(AuditActions.ToolRequested, Entity, tool.Id, tool.Name);
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);

        return await GetAsync(tool.Id, ct);
    }

    public async Task<PagedResponse<ToolSummaryResponse>> ListAsync(ToolQuery query, CancellationToken ct)
    {
        var tools = VisibleTools().AsNoTracking();

        if (query.Status is { } status) tools = tools.Where(t => t.Status == status);
        if (query.RiskLevel is { } risk) tools = tools.Where(t => t.RiskLevel == risk);
        if (query.DepartmentId is { } departmentId) tools = tools.Where(t => t.DepartmentId == departmentId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            tools = tools.Where(t => t.Name.Contains(term) || t.Vendor.Contains(term));
        }

        var total = await tools.CountAsync(ct);
        var items = await tools
            .OrderByDescending(t => t.Id)
            .Skip(query.Skip).Take(query.PageSize)
            .Select(t => new ToolSummaryResponse(t.Id, t.Name, t.Vendor, t.Department.Name, t.Status,
                t.RiskLevel, t.ProcessesPersonalData, t.CreatedAt))
            .ToListAsync(ct);

        return new PagedResponse<ToolSummaryResponse>(items, query.Page, query.PageSize, total);
    }

    public async Task<ToolDetailResponse> GetAsync(int id, CancellationToken ct)
    {
        var tool = await VisibleTools().AsNoTracking()
            .Include(t => t.Department)
            .Include(t => t.RequestedBy)
            .Include(t => t.AssessedBy)
            .Include(t => t.Reviews.OrderBy(r => r.Id)).ThenInclude(r => r.Reviewer)
            .SingleOrDefaultAsync(t => t.Id == id, ct)
            ?? throw ToolNotFound(id);

        var openIncidents = await db.Incidents.CountAsync(i => i.AiToolId == id && i.Status == IncidentStatus.Open, ct);

        return new ToolDetailResponse(
            tool.Id, tool.Name, tool.Vendor, tool.Purpose, tool.DepartmentId, tool.Department.Name,
            tool.RequestedBy.FullName, tool.Status, tool.ProcessesPersonalData,
            tool.RiskLevel, tool.AssessmentNotes, tool.AssessedBy?.FullName, tool.AssessedAt,
            tool.Reviews.Count(r => r.Decision == ReviewDecision.Approve),
            ApprovalsRequired(tool.RiskLevel),
            tool.Reviews.Select(r => new ReviewResponse(r.Reviewer.FullName, r.Decision, r.Notes, r.CreatedAt)).ToList(),
            openIncidents, tool.CreatedAt, tool.DecidedAt);
    }

    /// <summary>
    /// A risk officer sets the tool's risk level. Unacceptable risk rejects it straight away,
    /// and a tool that handles personal data can never be rated minimal risk.
    /// </summary>
    public async Task<ToolDetailResponse> AssessAsync(int id, AssessToolRequest request, CancellationToken ct)
    {
        var tool = await LoadForUpdateAsync(id, ct);
        var riskLevel = request.RiskLevel!.Value;

        EnsureStatus(tool, ToolStatus.PendingReview, "assessed");

        if (tool.RequestedById == currentUser.Id)
        {
            throw new ForbiddenException("You can't assess a tool you requested yourself.");
        }

        if (tool.Reviews.Count > 0)
        {
            throw new ConflictException("This tool already has reviews, so its risk level can no longer change.");
        }

        if (tool.ProcessesPersonalData && riskLevel == RiskLevel.Minimal)
        {
            throw new FieldValidationException(nameof(request.RiskLevel),
                "A tool that processes personal data can't be rated Minimal risk.");
        }

        tool.RiskLevel = riskLevel;
        tool.AssessmentNotes = request.Notes.Trim();
        tool.AssessedById = currentUser.Id;
        tool.AssessedAt = Now;
        tool.Touch();
        audit.Record(AuditActions.ToolAssessed, Entity, tool.Id, $"Risk level: {riskLevel}");

        if (riskLevel == RiskLevel.Unacceptable)
        {
            tool.Status = ToolStatus.Rejected;
            tool.DecidedAt = Now;
            audit.Record(AuditActions.ToolRejected, Entity, tool.Id, "Automatically rejected: unacceptable risk.");
        }

        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// A risk officer approves or rejects the tool. One rejection is final. High-risk tools need
    /// approvals from several different officers; other tools need one.
    /// </summary>
    public async Task<ToolDetailResponse> ReviewAsync(int id, ReviewToolRequest request, CancellationToken ct)
    {
        var tool = await LoadForUpdateAsync(id, ct);
        var decision = request.Decision!.Value;

        EnsureStatus(tool, ToolStatus.PendingReview, "reviewed");

        if (tool.RiskLevel is null)
        {
            throw new ConflictException("The tool must be risk-assessed before it can be reviewed.");
        }

        if (tool.RequestedById == currentUser.Id)
        {
            throw new ForbiddenException("You can't review a tool you requested yourself.");
        }

        if (tool.Reviews.Any(r => r.ReviewerId == currentUser.Id))
        {
            throw new ConflictException("You have already reviewed this tool. Another risk officer must give the next review.");
        }

        tool.Reviews.Add(new ToolReview
        {
            ReviewerId = currentUser.Id,
            Decision = decision,
            Notes = request.Notes?.Trim(),
            CreatedAt = Now
        });
        tool.Touch();
        audit.Record(AuditActions.ToolReviewed, Entity, tool.Id, decision.ToString());

        if (decision == ReviewDecision.Reject)
        {
            tool.Status = ToolStatus.Rejected;
            tool.DecidedAt = Now;
            audit.Record(AuditActions.ToolRejected, Entity, tool.Id, "Rejected by a risk officer.");
        }
        else
        {
            var approvals = tool.Reviews.Count(r => r.Decision == ReviewDecision.Approve);
            var required = ApprovalsRequired(tool.RiskLevel);

            if (approvals >= required)
            {
                tool.Status = ToolStatus.Approved;
                tool.DecidedAt = Now;
                audit.Record(AuditActions.ToolApproved, Entity, tool.Id, $"{approvals} of {required} approvals.");
            }
        }

        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Puts a suspended tool back in use, once no serious incident on it is still open.</summary>
    public async Task<ToolDetailResponse> ReinstateAsync(int id, CancellationToken ct)
    {
        var tool = await LoadForUpdateAsync(id, ct);

        EnsureStatus(tool, ToolStatus.Suspended, "reinstated");

        var blocking = await db.Incidents.CountAsync(i => i.AiToolId == id
            && i.Status == IncidentStatus.Open
            && (i.Severity == IncidentSeverity.High || i.Severity == IncidentSeverity.Critical), ct);

        if (blocking > 0)
        {
            throw new ConflictException($"Resolve the {blocking} open high or critical incident(s) on this tool before reinstating it.");
        }

        tool.Status = ToolStatus.Approved;
        tool.Touch();
        audit.Record(AuditActions.ToolReinstated, Entity, tool.Id);

        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Department leads and employees see their own department's tools only.</summary>
    internal IQueryable<AiTool> VisibleTools() =>
        currentUser.SeesAllDepartments
            ? db.AiTools
            : db.AiTools.Where(t => t.DepartmentId == currentUser.DepartmentId);

    internal static NotFoundException ToolNotFound(int id) => new($"Tool {id} was not found.");

    private int ApprovalsRequired(RiskLevel? risk) =>
        risk == RiskLevel.High ? governance.Value.HighRiskApprovalsRequired : 1;

    private async Task<AiTool> LoadForUpdateAsync(int id, CancellationToken ct) =>
        await VisibleTools().Include(t => t.Reviews).SingleOrDefaultAsync(t => t.Id == id, ct)
        ?? throw ToolNotFound(id);

    private static void EnsureStatus(AiTool tool, ToolStatus expected, string verb)
    {
        if (tool.Status != expected)
        {
            throw new ConflictException($"Only a tool that is {expected} can be {verb}; this one is {tool.Status}.");
        }
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
}

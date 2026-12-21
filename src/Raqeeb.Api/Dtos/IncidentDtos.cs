using System.ComponentModel.DataAnnotations;
using Raqeeb.Api.Domain;

namespace Raqeeb.Api.Dtos;

public record ReportIncidentRequest(
    [Required] IncidentSeverity? Severity,
    [Required] IncidentCategory? Category,
    [Required, StringLength(2000, MinimumLength = 10)] string Description);

public record ResolveIncidentRequest(
    [Required, StringLength(2000, MinimumLength = 10)] string Notes);

public class IncidentQuery : PageQuery
{
    public IncidentStatus? Status { get; set; }

    public IncidentSeverity? Severity { get; set; }

    public int? ToolId { get; set; }

    public bool? Overdue { get; set; }
}

public record IncidentResponse(
    int Id,
    int ToolId,
    string ToolName,
    IncidentSeverity Severity,
    IncidentCategory Category,
    string Description,
    IncidentStatus Status,
    string ReportedBy,
    DateTime CreatedAt,
    DateTime DueAt,
    bool IsOverdue,
    DateTime? ResolvedAt,
    string? ResolutionNotes,
    bool SuspendedTool);

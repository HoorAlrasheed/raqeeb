using Raqeeb.Api.Domain;

namespace Raqeeb.Api.Models;

/// <summary>A report that a tool did something wrong: a biased decision, a privacy leak, a wrong answer...</summary>
public class Incident
{
    public int Id { get; set; }

    public int AiToolId { get; set; }

    public AiTool AiTool { get; set; } = null!;

    public string ReportedById { get; set; } = null!;

    public AppUser ReportedBy { get; set; } = null!;

    public IncidentSeverity Severity { get; set; }

    public IncidentCategory Category { get; set; }

    public string Description { get; set; } = null!;

    public IncidentStatus Status { get; set; } = IncidentStatus.Open;

    public DateTime CreatedAt { get; set; }

    /// <summary>The deadline to resolve it, set from the severity's response time.</summary>
    public DateTime DueAt { get; set; }

    /// <summary>Set by the background monitor once an open incident passes its deadline.</summary>
    public bool IsOverdue { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public string? ResolvedById { get; set; }

    public AppUser? ResolvedBy { get; set; }

    public string? ResolutionNotes { get; set; }
}

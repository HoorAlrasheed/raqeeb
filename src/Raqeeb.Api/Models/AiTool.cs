using System.ComponentModel.DataAnnotations;
using Raqeeb.Api.Domain;

namespace Raqeeb.Api.Models;

/// <summary>An AI tool a department asked to use, and where it stands in the governance process.</summary>
public class AiTool
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string Vendor { get; set; } = null!;

    public string Purpose { get; set; } = null!;

    /// <summary>Whether the tool will receive personal data (names, IDs, health, and so on).</summary>
    public bool ProcessesPersonalData { get; set; }

    public ToolStatus Status { get; set; } = ToolStatus.PendingReview;

    public int DepartmentId { get; set; }

    public Department Department { get; set; } = null!;

    public string RequestedById { get; set; } = null!;

    public AppUser RequestedBy { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    // Risk assessment, filled in by a risk officer.
    public RiskLevel? RiskLevel { get; set; }

    public string? AssessmentNotes { get; set; }

    public string? AssessedById { get; set; }

    public AppUser? AssessedBy { get; set; }

    public DateTime? AssessedAt { get; set; }

    /// <summary>When the tool was finally approved or rejected.</summary>
    public DateTime? DecidedAt { get; set; }

    /// <summary>
    /// Optimistic concurrency token: changed on every update, so two officers acting on the
    /// same tool at the same moment cannot both win.
    /// </summary>
    [ConcurrencyCheck]
    public Guid Version { get; set; } = Guid.NewGuid();

    public List<ToolReview> Reviews { get; set; } = [];

    public List<ApiKey> ApiKeys { get; set; } = [];

    public List<Incident> Incidents { get; set; } = [];

    public void Touch() => Version = Guid.NewGuid();
}

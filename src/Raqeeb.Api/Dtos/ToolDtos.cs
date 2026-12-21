using System.ComponentModel.DataAnnotations;
using Raqeeb.Api.Domain;

namespace Raqeeb.Api.Dtos;

public record RequestToolRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [Required, StringLength(100, MinimumLength = 2)] string Vendor,
    [Required, StringLength(1000, MinimumLength = 10)] string Purpose,
    bool ProcessesPersonalData);

public record AssessToolRequest(
    [Required] RiskLevel? RiskLevel,
    [Required, StringLength(2000, MinimumLength = 10)] string Notes);

public record ReviewToolRequest(
    [Required] ReviewDecision? Decision,
    [StringLength(2000)] string? Notes);

public class ToolQuery : PageQuery
{
    public ToolStatus? Status { get; set; }

    public RiskLevel? RiskLevel { get; set; }

    public int? DepartmentId { get; set; }

    /// <summary>Matches the tool name or vendor.</summary>
    [StringLength(100)]
    public string? Search { get; set; }
}

public record ToolSummaryResponse(
    int Id,
    string Name,
    string Vendor,
    string Department,
    ToolStatus Status,
    RiskLevel? RiskLevel,
    bool ProcessesPersonalData,
    DateTime CreatedAt);

public record ReviewResponse(
    string ReviewerName,
    ReviewDecision Decision,
    string? Notes,
    DateTime CreatedAt);

public record ToolDetailResponse(
    int Id,
    string Name,
    string Vendor,
    string Purpose,
    int DepartmentId,
    string Department,
    string RequestedBy,
    ToolStatus Status,
    bool ProcessesPersonalData,
    RiskLevel? RiskLevel,
    string? AssessmentNotes,
    string? AssessedBy,
    DateTime? AssessedAt,
    int ApprovalsReceived,
    int ApprovalsRequired,
    IReadOnlyList<ReviewResponse> Reviews,
    int OpenIncidents,
    DateTime CreatedAt,
    DateTime? DecidedAt);

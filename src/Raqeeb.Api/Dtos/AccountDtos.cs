using System.ComponentModel.DataAnnotations;

namespace Raqeeb.Api.Dtos;

public record CreateAccountRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required] string Password,
    [Required] string Role,
    int? DepartmentId);

public record AccountResponse(
    string Id,
    string FullName,
    string Email,
    string Role,
    int? DepartmentId,
    string? DepartmentName);

/// <summary>Everything the platform holds about the signed-in person (right of access).</summary>
public record PersonalDataExport(
    AccountResponse Profile,
    DateTime AccountCreatedAt,
    IReadOnlyList<ToolSummaryResponse> ToolsRequested,
    IReadOnlyList<IncidentResponse> IncidentsReported,
    IReadOnlyList<AuditLogResponse> MyActivity,
    DateTime ExportedAt);

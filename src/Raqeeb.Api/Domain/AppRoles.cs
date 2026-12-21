namespace Raqeeb.Api.Domain;

/// <summary>
/// The five roles of the platform. Each user holds exactly one.
/// </summary>
public static class AppRoles
{
    /// <summary>Manages departments and accounts.</summary>
    public const string PlatformAdmin = "PLATFORM_ADMIN";

    /// <summary>Requests AI tools for their department and issues its API keys.</summary>
    public const string DepartmentLead = "DEPARTMENT_LEAD";

    /// <summary>Assesses the risk of requested tools and approves or rejects them.</summary>
    public const string RiskOfficer = "RISK_OFFICER";

    /// <summary>Uses approved tools and reports incidents.</summary>
    public const string Employee = "EMPLOYEE";

    /// <summary>Read-only access to the audit trail and the dashboard.</summary>
    public const string Auditor = "AUDITOR";

    public static readonly IReadOnlyList<string> All =
        [PlatformAdmin, DepartmentLead, RiskOfficer, Employee, Auditor];

    /// <summary>Roles that see every department's tools, not only their own.</summary>
    public static bool SeesAllDepartments(string role) =>
        role is PlatformAdmin or RiskOfficer or Auditor;

    /// <summary>Roles that must belong to a department.</summary>
    public static bool RequiresDepartment(string role) =>
        role is DepartmentLead or Employee;

    /// <summary>Roles that must not belong to a department.</summary>
    public static bool ForbidsDepartment(string role) =>
        role is PlatformAdmin or Auditor;
}

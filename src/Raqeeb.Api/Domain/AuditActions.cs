namespace Raqeeb.Api.Domain;

/// <summary>
/// The names written to the audit trail. Kept in one place so they stay consistent
/// and can be filtered on reliably.
/// </summary>
public static class AuditActions
{
    public const string LoginSucceeded = "LOGIN_SUCCEEDED";
    public const string LoginFailed = "LOGIN_FAILED";
    public const string AccountLockedOut = "ACCOUNT_LOCKED_OUT";
    public const string RefreshTokenReuseDetected = "REFRESH_TOKEN_REUSE_DETECTED";
    public const string LoggedOut = "LOGGED_OUT";
    public const string AccountCreated = "ACCOUNT_CREATED";
    public const string PersonalDataExported = "PERSONAL_DATA_EXPORTED";

    public const string DepartmentCreated = "DEPARTMENT_CREATED";

    public const string ToolRequested = "TOOL_REQUESTED";
    public const string ToolAssessed = "TOOL_ASSESSED";
    public const string ToolReviewed = "TOOL_REVIEWED";
    public const string ToolApproved = "TOOL_APPROVED";
    public const string ToolRejected = "TOOL_REJECTED";
    public const string ToolSuspended = "TOOL_SUSPENDED";
    public const string ToolReinstated = "TOOL_REINSTATED";

    public const string ApiKeyCreated = "API_KEY_CREATED";
    public const string ApiKeyRevoked = "API_KEY_REVOKED";

    public const string IncidentReported = "INCIDENT_REPORTED";
    public const string IncidentResolved = "INCIDENT_RESOLVED";
    public const string IncidentOverdue = "INCIDENT_OVERDUE";
}

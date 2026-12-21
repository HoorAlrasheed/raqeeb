namespace Raqeeb.Api.Domain;

/// <summary>
/// Risk levels of an AI tool, following the four-level risk typology of the
/// Saudi AI Ethics Principles (from little or no risk to unacceptable risk).
/// </summary>
public enum RiskLevel
{
    Minimal,
    Limited,
    High,
    Unacceptable
}

/// <summary>Where a tool is in its lifecycle.</summary>
public enum ToolStatus
{
    PendingReview,
    Approved,
    Rejected,
    Suspended
}

public enum ReviewDecision
{
    Approve,
    Reject
}

public enum IncidentSeverity
{
    Low,
    Medium,
    High,
    Critical
}

public enum IncidentCategory
{
    Bias,
    Privacy,
    Accuracy,
    Security,
    Other
}

public enum IncidentStatus
{
    Open,
    Resolved
}

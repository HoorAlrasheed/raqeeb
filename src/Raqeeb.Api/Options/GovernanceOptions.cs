using System.ComponentModel.DataAnnotations;

namespace Raqeeb.Api.Options;

/// <summary>The governance rules an organization can tune without changing code.</summary>
public class GovernanceOptions
{
    public const string SectionName = "Governance";

    /// <summary>How many different risk officers must approve a high-risk tool.</summary>
    [Range(1, 5)]
    public int HighRiskApprovalsRequired { get; set; } = 2;

    /// <summary>How many open high-severity incidents suspend a tool automatically.</summary>
    [Range(1, 20)]
    public int HighIncidentsToSuspend { get; set; } = 3;

    /// <summary>The largest daily limit a single API key may have.</summary>
    [Range(1, 1_000_000)]
    public int MaxDailyLimit { get; set; } = 10_000;

    /// <summary>The most active keys one tool may have at the same time.</summary>
    [Range(1, 100)]
    public int MaxActiveKeysPerTool { get; set; } = 10;
}

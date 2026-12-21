using System.ComponentModel.DataAnnotations;
using Raqeeb.Api.Domain;

namespace Raqeeb.Api.Options;

/// <summary>How fast each incident severity must be resolved, and how often deadlines are checked.</summary>
public class IncidentSlaOptions
{
    public const string SectionName = "IncidentSla";

    /// <summary>Turns the background deadline monitor on or off.</summary>
    public bool MonitorEnabled { get; set; } = true;

    [Range(5, 86_400)]
    public int CheckIntervalSeconds { get; set; } = 60;

    [Range(1, 720)]
    public int CriticalHours { get; set; } = 4;

    [Range(1, 720)]
    public int HighHours { get; set; } = 24;

    [Range(1, 720)]
    public int MediumHours { get; set; } = 72;

    [Range(1, 720)]
    public int LowHours { get; set; } = 168;

    public TimeSpan ResponseTimeFor(IncidentSeverity severity) => TimeSpan.FromHours(severity switch
    {
        IncidentSeverity.Critical => CriticalHours,
        IncidentSeverity.High => HighHours,
        IncidentSeverity.Medium => MediumHours,
        _ => LowHours
    });
}

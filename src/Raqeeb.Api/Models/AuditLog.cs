namespace Raqeeb.Api.Models;

/// <summary>
/// One entry in the audit trail. Entries are append-only: the database context refuses
/// any attempt to change or delete one.
/// </summary>
public class AuditLog
{
    public long Id { get; set; }

    public DateTime Timestamp { get; set; }

    /// <summary>The user who acted, or null for the system and for failed sign-ins.</summary>
    public string? ActorId { get; set; }

    public string? ActorEmail { get; set; }

    public string Action { get; set; } = null!;

    public string EntityType { get; set; } = null!;

    public string EntityId { get; set; } = null!;

    public string? Details { get; set; }

    /// <summary>Links the entry to the HTTP request that caused it.</summary>
    public string? CorrelationId { get; set; }
}

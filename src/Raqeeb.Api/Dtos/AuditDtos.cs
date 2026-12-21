using System.ComponentModel.DataAnnotations;

namespace Raqeeb.Api.Dtos;

public class AuditQuery : PageQuery
{
    [StringLength(60)]
    public string? Action { get; set; }

    [StringLength(60)]
    public string? EntityType { get; set; }

    [StringLength(100)]
    public string? EntityId { get; set; }

    [StringLength(100)]
    public string? ActorId { get; set; }

    public DateTime? From { get; set; }

    public DateTime? To { get; set; }
}

public record AuditLogResponse(
    long Id,
    DateTime Timestamp,
    string? ActorId,
    string? ActorEmail,
    string Action,
    string EntityType,
    string EntityId,
    string? Details,
    string? CorrelationId);

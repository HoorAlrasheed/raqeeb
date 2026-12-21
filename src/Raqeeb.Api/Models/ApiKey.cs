namespace Raqeeb.Api.Models;

/// <summary>
/// A key a department uses to call an approved tool through the gateway.
/// The key itself is shown once at creation; only its SHA-256 hash is stored.
/// </summary>
public class ApiKey
{
    public int Id { get; set; }

    public int AiToolId { get; set; }

    public AiTool AiTool { get; set; } = null!;

    public string Name { get; set; } = null!;

    /// <summary>The first characters of the key, so people can tell their keys apart.</summary>
    public string Prefix { get; set; } = null!;

    public string KeyHash { get; set; } = null!;

    public int DailyLimit { get; set; }

    public string CreatedById { get; set; } = null!;

    public AppUser CreatedBy { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    public DateTime? LastUsedAt { get; set; }

    public List<UsageRecord> Usage { get; set; } = [];

    public bool IsActive(DateTime now) => RevokedAt is null && (ExpiresAt is null || ExpiresAt > now);
}

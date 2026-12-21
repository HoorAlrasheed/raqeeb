namespace Raqeeb.Api.Models;

/// <summary>
/// A long-lived token used to get a new access token. Only its SHA-256 hash is stored.
/// Each token is used once: refreshing revokes it and issues a new one (rotation).
/// </summary>
public class RefreshToken
{
    public int Id { get; set; }

    public string UserId { get; set; } = null!;

    public AppUser User { get; set; } = null!;

    public string TokenHash { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    public bool IsActive(DateTime now) => RevokedAt is null && ExpiresAt > now;
}

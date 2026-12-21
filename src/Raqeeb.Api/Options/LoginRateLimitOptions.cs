using System.ComponentModel.DataAnnotations;

namespace Raqeeb.Api.Options;

/// <summary>Caps sign-in attempts per client address to slow down password guessing.</summary>
public class LoginRateLimitOptions
{
    public const string SectionName = "LoginRateLimit";

    public const string PolicyName = "login";

    [Range(1, 10_000)]
    public int PermitLimit { get; set; } = 10;

    [Range(1, 3600)]
    public int WindowSeconds { get; set; } = 60;
}

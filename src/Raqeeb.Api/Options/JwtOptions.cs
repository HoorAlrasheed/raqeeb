using System.ComponentModel.DataAnnotations;

namespace Raqeeb.Api.Options;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Secret used to sign tokens. Kept in User Secrets, never in source control.</summary>
    [Required, MinLength(32)]
    public string SigningKey { get; set; } = null!;

    [Required]
    public string Issuer { get; set; } = "Raqeeb";

    [Required]
    public string Audience { get; set; } = "Raqeeb.Api";

    [Range(1, 1440)]
    public int AccessTokenMinutes { get; set; } = 15;

    [Range(1, 90)]
    public int RefreshTokenDays { get; set; } = 7;
}

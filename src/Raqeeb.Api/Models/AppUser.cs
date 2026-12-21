using Microsoft.AspNetCore.Identity;

namespace Raqeeb.Api.Models;

public class AppUser : IdentityUser
{
    public string FullName { get; set; } = null!;

    /// <summary>Required for department leads and employees, optional for risk officers.</summary>
    public int? DepartmentId { get; set; }

    public Department? Department { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<RefreshToken> RefreshTokens { get; set; } = [];
}

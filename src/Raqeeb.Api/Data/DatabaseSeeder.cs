using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Models;
using Raqeeb.Api.Options;

namespace Raqeeb.Api.Data;

/// <summary>
/// Prepares the database on startup: applies migrations when asked to, creates the first
/// administrator, and (in development) one demo account per role. Safe to run every time.
/// </summary>
public sealed class DatabaseSeeder(
    RaqeebDbContext db,
    UserManager<AppUser> userManager,
    IOptions<SeedOptions> options,
    IConfiguration configuration,
    TimeProvider clock,
    ILogger<DatabaseSeeder> logger)
{
    private static readonly (string Email, string Name, string Role, int? DepartmentId)[] DemoUsers =
    [
        ("lead.finance@raqeeb.demo", "Finance Lead", AppRoles.DepartmentLead, 1),
        ("lead.hr@raqeeb.demo", "HR Lead", AppRoles.DepartmentLead, 2),
        ("risk.officer1@raqeeb.demo", "Risk Officer One", AppRoles.RiskOfficer, 5),
        ("risk.officer2@raqeeb.demo", "Risk Officer Two", AppRoles.RiskOfficer, 5),
        ("employee.finance@raqeeb.demo", "Finance Employee", AppRoles.Employee, 1),
        ("auditor@raqeeb.demo", "Internal Auditor", AppRoles.Auditor, null)
    ];

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (configuration.GetValue<bool>("Database:MigrateOnStartup"))
        {
            await db.Database.MigrateAsync(ct);
        }

        var seed = options.Value;

        if (string.IsNullOrWhiteSpace(seed.AdminEmail) || string.IsNullOrWhiteSpace(seed.AdminPassword))
        {
            logger.LogWarning("Seed:AdminEmail or Seed:AdminPassword is not set, so no administrator was created.");
        }
        else
        {
            await EnsureUserAsync(seed.AdminEmail, "Platform Administrator", AppRoles.PlatformAdmin, null, seed.AdminPassword);
        }

        if (seed.DemoUsers)
        {
            if (string.IsNullOrWhiteSpace(seed.DemoPassword))
            {
                logger.LogWarning("Seed:DemoUsers is on but Seed:DemoPassword is not set, so no demo accounts were created.");
                return;
            }

            foreach (var (email, name, role, departmentId) in DemoUsers)
            {
                await EnsureUserAsync(email, name, role, departmentId, seed.DemoPassword);
            }
        }
    }

    private async Task EnsureUserAsync(string email, string fullName, string role, int? departmentId, string password)
    {
        if (await userManager.FindByEmailAsync(email) is not null) return;

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            DepartmentId = departmentId,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };

        var created = await userManager.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            throw new InvalidOperationException($"Could not create {email}: " +
                string.Join("; ", created.Errors.Select(e => e.Description)));
        }

        var roleAdded = await userManager.AddToRoleAsync(user, role);
        if (!roleAdded.Succeeded)
        {
            throw new InvalidOperationException($"Could not give {email} the {role} role: " +
                string.Join("; ", roleAdded.Errors.Select(e => e.Description)));
        }

        logger.LogInformation("Created {Role} account {Email}.", role, email);
    }
}

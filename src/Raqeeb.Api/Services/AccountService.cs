using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raqeeb.Api.Data;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Infrastructure;
using Raqeeb.Api.Models;
using Raqeeb.Api.Options;

namespace Raqeeb.Api.Services;

public sealed class AccountService(
    RaqeebDbContext db,
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    TokenService tokens,
    AuditService audit,
    ICurrentUser currentUser,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider clock)
{
    private const string RefreshTokenPrefix = "rqr_";
    private const string InvalidCredentials = "Invalid email or password.";

    public async Task<TokenResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email);

        if (user is null)
        {
            audit.Record(AuditActions.LoginFailed, "Account", "unknown", $"Unknown email: {request.Email}");
            await db.SaveChangesAsync(ct);
            throw new UnauthorizedException(InvalidCredentials);
        }

        // lockoutOnFailure: after too many wrong passwords the account is locked for a while.
        var result = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            audit.Record(AuditActions.AccountLockedOut, "Account", user.Id, actorId: user.Id, actorEmail: user.Email);
            await db.SaveChangesAsync(ct);
            throw new LockedException("This account is temporarily locked after too many failed sign-in attempts. Try again later.");
        }

        if (!result.Succeeded)
        {
            audit.Record(AuditActions.LoginFailed, "Account", user.Id, "Wrong password", user.Id, user.Email);
            await db.SaveChangesAsync(ct);
            throw new UnauthorizedException(InvalidCredentials);
        }

        var response = await IssueTokensAsync(user);
        audit.Record(AuditActions.LoginSucceeded, "Account", user.Id, actorId: user.Id, actorEmail: user.Email);
        await db.SaveChangesAsync(ct);
        return response;
    }

    /// <summary>
    /// Trades a refresh token for a new token pair. Each refresh token works once. If a token that was
    /// already used shows up again, it was probably stolen, so every session of that user is ended.
    /// </summary>
    public async Task<TokenResponse> RefreshAsync(RefreshRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var hash = SecretHasher.Hash(request.RefreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User).SingleOrDefaultAsync(t => t.TokenHash == hash, ct)
            ?? throw new UnauthorizedException("The refresh token is not valid.");

        if (stored.RevokedAt is not null)
        {
            await db.RefreshTokens
                .Where(t => t.UserId == stored.UserId && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);

            audit.Record(AuditActions.RefreshTokenReuseDetected, "Account", stored.UserId,
                "A used refresh token was presented again; all sessions were ended.", stored.UserId, stored.User.Email);
            await db.SaveChangesAsync(ct);
            throw new UnauthorizedException("The refresh token is not valid.");
        }

        if (stored.ExpiresAt <= now || await userManager.IsLockedOutAsync(stored.User))
        {
            throw new UnauthorizedException("The refresh token is not valid.");
        }

        stored.RevokedAt = now;
        var response = await IssueTokensAsync(stored.User);
        await db.SaveChangesAsync(ct);
        return response;
    }

    public async Task LogoutAsync(RefreshRequest request, CancellationToken ct)
    {
        var hash = SecretHasher.Hash(request.RefreshToken);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(
            t => t.TokenHash == hash && t.UserId == currentUser.Id, ct);

        // Logging out twice, or with someone else's token, quietly does nothing.
        if (stored is null || stored.RevokedAt is not null) return;

        stored.RevokedAt = clock.GetUtcNow().UtcDateTime;
        audit.Record(AuditActions.LoggedOut, "Account", currentUser.Id);
        await db.SaveChangesAsync(ct);
    }

    public async Task<AccountResponse> CreateAsync(CreateAccountRequest request, CancellationToken ct)
    {
        if (!AppRoles.All.Contains(request.Role))
        {
            throw new FieldValidationException(nameof(request.Role),
                $"Role must be one of: {string.Join(", ", AppRoles.All)}.");
        }

        if (AppRoles.RequiresDepartment(request.Role) && request.DepartmentId is null)
        {
            throw new FieldValidationException(nameof(request.DepartmentId), $"A {request.Role} must belong to a department.");
        }

        if (AppRoles.ForbidsDepartment(request.Role) && request.DepartmentId is not null)
        {
            throw new FieldValidationException(nameof(request.DepartmentId), $"A {request.Role} works across all departments and can't belong to one.");
        }

        Department? department = null;
        if (request.DepartmentId is { } departmentId)
        {
            department = await db.Departments.FindAsync([departmentId], ct)
                ?? throw new FieldValidationException(nameof(request.DepartmentId), $"Department {departmentId} doesn't exist.");
        }

        if (await userManager.FindByEmailAsync(request.Email) is not null)
        {
            throw new ConflictException("An account with this email already exists.");
        }

        var user = new AppUser
        {
            UserName = request.Email,
            Email = request.Email,
            FullName = request.FullName.Trim(),
            DepartmentId = department?.Id,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };

        // Creating the user and giving it a role happen in one transaction: never half an account.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            throw new FieldValidationException(new Dictionary<string, string[]>
            {
                [nameof(request.Password)] = created.Errors.Select(e => e.Description).ToArray()
            });
        }

        var roleAdded = await userManager.AddToRoleAsync(user, request.Role);
        if (!roleAdded.Succeeded)
        {
            throw new InvalidOperationException("Failed to assign the role: " + string.Join("; ", roleAdded.Errors.Select(e => e.Description)));
        }

        audit.Record(AuditActions.AccountCreated, "Account", user.Id, $"{user.Email} as {request.Role}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new AccountResponse(user.Id, user.FullName, user.Email, request.Role, department?.Id, department?.Name);
    }

    public async Task<AccountResponse> GetMeAsync(CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Include(u => u.Department)
            .SingleOrDefaultAsync(u => u.Id == currentUser.Id, ct)
            ?? throw new NotFoundException("Account not found.");

        return new AccountResponse(user.Id, user.FullName, user.Email!, currentUser.Role, user.DepartmentId, user.Department?.Name);
    }

    /// <summary>Gives the signed-in person a copy of all personal data the platform holds about them.</summary>
    public async Task<PersonalDataExport> ExportMyDataAsync(CancellationToken ct)
    {
        var me = currentUser.Id;
        var profile = await GetMeAsync(ct);
        var createdAt = await db.Users.Where(u => u.Id == me).Select(u => u.CreatedAt).SingleAsync(ct);

        var tools = await db.AiTools.AsNoTracking()
            .Where(t => t.RequestedById == me)
            .OrderBy(t => t.Id)
            .Select(t => new ToolSummaryResponse(t.Id, t.Name, t.Vendor, t.Department.Name, t.Status,
                t.RiskLevel, t.ProcessesPersonalData, t.CreatedAt))
            .ToListAsync(ct);

        var incidents = await db.Incidents.AsNoTracking()
            .Where(i => i.ReportedById == me)
            .OrderBy(i => i.Id)
            .Select(IncidentService.Projection)
            .ToListAsync(ct);

        var activity = await db.AuditLogs.AsNoTracking()
            .Where(l => l.ActorId == me)
            .OrderBy(l => l.Id)
            .Select(l => AuditService.ToResponse(l))
            .ToListAsync(ct);

        audit.Record(AuditActions.PersonalDataExported, "Account", me);
        await db.SaveChangesAsync(ct);

        return new PersonalDataExport(profile, createdAt, tools, incidents, activity, clock.GetUtcNow().UtcDateTime);
    }

    private async Task<TokenResponse> IssueTokensAsync(AppUser user)
    {
        var role = (await userManager.GetRolesAsync(user)).Single();
        var (accessToken, accessExpiresAt) = tokens.CreateAccessToken(user, role);

        var refreshToken = SecretHasher.NewSecret(RefreshTokenPrefix);
        var now = clock.GetUtcNow().UtcDateTime;
        var refreshExpiresAt = now.AddDays(jwtOptions.Value.RefreshTokenDays);

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = SecretHasher.Hash(refreshToken),
            CreatedAt = now,
            ExpiresAt = refreshExpiresAt
        });

        return new TokenResponse(accessToken, accessExpiresAt, refreshToken, refreshExpiresAt, role);
    }
}

using System.Security.Claims;
using Raqeeb.Api.Domain;

namespace Raqeeb.Api.Infrastructure;

/// <summary>Who is making the current request, read from the validated access token.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    string Id { get; }

    string Email { get; }

    string Role { get; }

    int? DepartmentId { get; }

    string? CorrelationId { get; }

    bool SeesAllDepartments => AppRoles.SeesAllDepartments(Role);
}

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string DepartmentClaim = "department_id";

    private ClaimsPrincipal Principal => accessor.HttpContext?.User ?? new ClaimsPrincipal();

    public bool IsAuthenticated => Principal.Identity?.IsAuthenticated == true;

    public string Id => Find("sub") ?? throw new UnauthorizedException("The access token has no subject.");

    public string Email => Find("email") ?? string.Empty;

    public string Role => Find("role") ?? string.Empty;

    public int? DepartmentId => int.TryParse(Find(DepartmentClaim), out var id) ? id : null;

    public string? CorrelationId => accessor.HttpContext?.Items[CorrelationIdMiddleware.ItemKey] as string;

    private string? Find(string type) => Principal.FindFirst(type)?.Value;
}

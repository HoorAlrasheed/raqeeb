using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Services;

namespace Raqeeb.Api.Controllers;

[ApiController]
[Route("api/keys")]
[Authorize(Roles = $"{AppRoles.DepartmentLead},{AppRoles.PlatformAdmin}")]
public class KeysController(ApiKeyService keys) : ControllerBase
{
    /// <summary>Revokes a key immediately. Revoking twice is harmless.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(int id, CancellationToken ct)
    {
        await keys.RevokeAsync(id, ct);
        return NoContent();
    }
}

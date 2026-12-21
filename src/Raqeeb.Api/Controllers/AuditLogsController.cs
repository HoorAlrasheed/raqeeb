using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Services;

namespace Raqeeb.Api.Controllers;

/// <summary>Read-only by design: the API has no endpoint that changes or deletes audit entries.</summary>
[ApiController]
[Route("api/audit-logs")]
[Authorize(Roles = $"{AppRoles.Auditor},{AppRoles.PlatformAdmin}")]
[Produces("application/json")]
public class AuditLogsController(AuditService audit) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<AuditLogResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<AuditLogResponse>>> List([FromQuery] AuditQuery query, CancellationToken ct) =>
        Ok(await audit.ListAsync(query, ct));
}

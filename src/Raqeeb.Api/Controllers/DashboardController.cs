using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Services;

namespace Raqeeb.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = $"{AppRoles.PlatformAdmin},{AppRoles.RiskOfficer},{AppRoles.Auditor}")]
[Produces("application/json")]
public class DashboardController(DashboardService dashboard) : ControllerBase
{
    /// <summary>Counts of tools, incidents, keys and today's calls across the organization.</summary>
    [HttpGet]
    [ProducesResponseType<DashboardResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardResponse>> Get(CancellationToken ct) =>
        Ok(await dashboard.GetAsync(ct));
}

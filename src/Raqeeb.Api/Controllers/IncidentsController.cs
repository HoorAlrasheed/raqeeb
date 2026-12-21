using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Services;

namespace Raqeeb.Api.Controllers;

[ApiController]
[Route("api/incidents")]
[Produces("application/json")]
public class IncidentsController(IncidentService incidents) : ControllerBase
{
    /// <summary>Lists incidents across all tools, filtered and paged.</summary>
    [HttpGet]
    [Authorize(Roles = $"{AppRoles.RiskOfficer},{AppRoles.PlatformAdmin},{AppRoles.Auditor}")]
    [ProducesResponseType<PagedResponse<IncidentResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<IncidentResponse>>> List([FromQuery] IncidentQuery query, CancellationToken ct) =>
        Ok(await incidents.ListAsync(query, ct));

    /// <summary>Marks an incident as resolved, with what was done about it (risk officers).</summary>
    [HttpPost("{id:int}/resolution")]
    [Authorize(Roles = AppRoles.RiskOfficer)]
    [ProducesResponseType<IncidentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IncidentResponse>> Resolve(int id, ResolveIncidentRequest request, CancellationToken ct) =>
        Ok(await incidents.ResolveAsync(id, request, ct));
}

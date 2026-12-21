using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Services;

namespace Raqeeb.Api.Controllers;

[ApiController]
[Route("api/tools")]
[Authorize]
[Produces("application/json")]
public class ToolsController(ToolService tools, ApiKeyService keys, IncidentService incidents) : ControllerBase
{
    private const string Requesters = $"{AppRoles.DepartmentLead},{AppRoles.RiskOfficer}";
    private const string KeyManagers = $"{AppRoles.DepartmentLead},{AppRoles.PlatformAdmin}";
    private const string KeyViewers = $"{AppRoles.DepartmentLead},{AppRoles.PlatformAdmin},{AppRoles.RiskOfficer}";
    private const string Reporters = $"{AppRoles.Employee},{AppRoles.DepartmentLead},{AppRoles.RiskOfficer},{AppRoles.PlatformAdmin}";

    /// <summary>Asks to use a new AI tool in your department. It starts pending review.</summary>
    [HttpPost]
    [Authorize(Roles = Requesters)]
    [ProducesResponseType<ToolDetailResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ToolDetailResponse>> RequestTool(RequestToolRequest request, CancellationToken ct)
    {
        var tool = await tools.RequestAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = tool.Id }, tool);
    }

    /// <summary>Lists tools, filtered and paged. Leads and employees see their own department only.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResponse<ToolSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<ToolSummaryResponse>>> List([FromQuery] ToolQuery query, CancellationToken ct) =>
        Ok(await tools.ListAsync(query, ct));

    /// <summary>One tool with its assessment and reviews.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ToolDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ToolDetailResponse>> Get(int id, CancellationToken ct) =>
        Ok(await tools.GetAsync(id, ct));

    /// <summary>Sets the tool's risk level (risk officers). Unacceptable risk rejects it at once.</summary>
    [HttpPost("{id:int}/assessment")]
    [Authorize(Roles = AppRoles.RiskOfficer)]
    [ProducesResponseType<ToolDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ToolDetailResponse>> Assess(int id, AssessToolRequest request, CancellationToken ct) =>
        Ok(await tools.AssessAsync(id, request, ct));

    /// <summary>Approves or rejects the tool (risk officers). High-risk tools need several approvals.</summary>
    [HttpPost("{id:int}/reviews")]
    [Authorize(Roles = AppRoles.RiskOfficer)]
    [ProducesResponseType<ToolDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ToolDetailResponse>> Review(int id, ReviewToolRequest request, CancellationToken ct) =>
        Ok(await tools.ReviewAsync(id, request, ct));

    /// <summary>Puts a suspended tool back in use once its serious incidents are resolved (risk officers).</summary>
    [HttpPost("{id:int}/reinstatement")]
    [Authorize(Roles = AppRoles.RiskOfficer)]
    [ProducesResponseType<ToolDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ToolDetailResponse>> Reinstate(int id, CancellationToken ct) =>
        Ok(await tools.ReinstateAsync(id, ct));

    /// <summary>Issues an API key for an approved tool. The full key is shown only in this response.</summary>
    [HttpPost("{id:int}/keys")]
    [Authorize(Roles = KeyManagers)]
    [ProducesResponseType<ApiKeyCreatedResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiKeyCreatedResponse>> CreateKey(int id, CreateApiKeyRequest request, CancellationToken ct)
    {
        var key = await keys.CreateAsync(id, request, ct);
        return CreatedAtAction(nameof(ListKeys), new { id }, key);
    }

    /// <summary>The tool's keys with today's usage. Secrets are never returned.</summary>
    [HttpGet("{id:int}/keys")]
    [Authorize(Roles = KeyViewers)]
    [ProducesResponseType<IReadOnlyList<ApiKeyResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ApiKeyResponse>>> ListKeys(int id, CancellationToken ct) =>
        Ok(await keys.ListAsync(id, ct));

    /// <summary>Reports that the tool did something wrong. Serious reports suspend the tool automatically.</summary>
    [HttpPost("{id:int}/incidents")]
    [Authorize(Roles = Reporters)]
    [ProducesResponseType<IncidentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IncidentResponse>> ReportIncident(int id, ReportIncidentRequest request, CancellationToken ct)
    {
        var incident = await incidents.ReportAsync(id, request, ct);
        return Created($"/api/incidents/{incident.Id}", incident);
    }
}

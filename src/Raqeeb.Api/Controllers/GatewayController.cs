using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Services;

namespace Raqeeb.Api.Controllers;

[ApiController]
[Route("api/gateway")]
[Produces("application/json")]
public class GatewayController(GatewayService gateway) : ControllerBase
{
    public const string ApiKeyHeader = "X-Api-Key";

    /// <summary>Calls an approved AI tool with an API key in the X-Api-Key header.</summary>
    /// <remarks>Counts against the key's daily limit. Returns 429 with Retry-After once the limit is reached.</remarks>
    [HttpPost("invoke")]
    [AllowAnonymous]
    [ProducesResponseType<InvokeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<InvokeResponse>> Invoke(
        [FromHeader(Name = ApiKeyHeader)] string? apiKey,
        InvokeRequest request,
        CancellationToken ct) =>
        Ok(await gateway.InvokeAsync(apiKey, request, ct));
}

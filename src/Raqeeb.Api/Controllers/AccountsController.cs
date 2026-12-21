using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Services;

namespace Raqeeb.Api.Controllers;

[ApiController]
[Route("api/accounts")]
[Authorize]
[Produces("application/json")]
public class AccountsController(AccountService accounts) : ControllerBase
{
    /// <summary>Creates a staff account with one role (platform admin only).</summary>
    [HttpPost]
    [Authorize(Roles = AppRoles.PlatformAdmin)]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> Create(CreateAccountRequest request, CancellationToken ct)
    {
        var account = await accounts.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Me), null, account);
    }

    /// <summary>The signed-in account.</summary>
    [HttpGet("me")]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AccountResponse>> Me(CancellationToken ct) =>
        Ok(await accounts.GetMeAsync(ct));

    /// <summary>Downloads every piece of personal data the platform holds about the signed-in person.</summary>
    /// <remarks>Supports the data subject's right of access under personal data protection rules.</remarks>
    [HttpGet("me/data-export")]
    [ProducesResponseType<PersonalDataExport>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PersonalDataExport>> ExportMyData(CancellationToken ct) =>
        Ok(await accounts.ExportMyDataAsync(ct));
}

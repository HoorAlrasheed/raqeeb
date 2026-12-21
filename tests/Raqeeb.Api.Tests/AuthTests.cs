using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Tests.Infrastructure;

namespace Raqeeb.Api.Tests;

public class AuthTests(RaqeebApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Login_with_correct_password_returns_both_tokens_and_the_role()
    {
        var tokens = await LoginAsync(Users.FinanceLead);

        Assert.False(string.IsNullOrWhiteSpace(tokens.AccessToken));
        Assert.StartsWith("rqr_", tokens.RefreshToken);
        Assert.Equal(AppRoles.DepartmentLead, tokens.Role);
        Assert.True(tokens.RefreshTokenExpiresAt > tokens.AccessTokenExpiresAt);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_answer()
    {
        var wrongPassword = await Anonymous().PostAsJsonAsync("/api/auth/login", new LoginRequest(Users.HrLead, "Wrong@Pass123"));
        var unknownEmail = await Anonymous().PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody@raqeeb.demo", "Wrong@Pass123"));

        await ExpectAsync(wrongPassword, HttpStatusCode.Unauthorized);
        await ExpectAsync(unknownEmail, HttpStatusCode.Unauthorized);
        Assert.Equal(
            (await ReadAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>(wrongPassword)).Detail,
            (await ReadAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>(unknownEmail)).Detail);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_against_the_right_one()
    {
        var create = await (await SignInAsync(Users.Admin)).PostAsJsonAsync("/api/accounts",
            new CreateAccountRequest("Lockout Target", "lockout@raqeeb.test", RaqeebApiFactory.Password, AppRoles.Employee, 1), Json);
        await ExpectAsync(create, HttpStatusCode.Created);

        for (var i = 0; i < 5; i++)
        {
            await Anonymous().PostAsJsonAsync("/api/auth/login", new LoginRequest("lockout@raqeeb.test", "Wrong@Pass123"));
        }

        var withRightPassword = await Anonymous().PostAsJsonAsync("/api/auth/login",
            new LoginRequest("lockout@raqeeb.test", RaqeebApiFactory.Password));

        await ExpectAsync(withRightPassword, (HttpStatusCode)423);
    }

    [Fact]
    public async Task Protected_endpoints_reject_requests_without_a_token()
    {
        var response = await Anonymous().GetAsync("/api/tools");

        await ExpectAsync(response, HttpStatusCode.Unauthorized);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_tampered_access_token_is_rejected()
    {
        var tokens = await LoginAsync(Users.FinanceLead);
        var client = Anonymous();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken[..^4] + "AAAA");

        await ExpectAsync(await client.GetAsync("/api/tools"), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_rotates_the_token_so_the_old_one_stops_working()
    {
        var first = await LoginAsync(Users.HrLead);

        var refreshed = await Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken));
        await ExpectAsync(refreshed, HttpStatusCode.OK);
        var second = await ReadAsync<TokenResponse>(refreshed);

        Assert.NotEqual(first.RefreshToken, second.RefreshToken);

        var reused = await Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken));
        await ExpectAsync(reused, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Reusing_an_old_refresh_token_ends_every_session_of_that_user()
    {
        var first = await LoginAsync(Users.Auditor);
        var second = await ReadAsync<TokenResponse>(
            await Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken)));

        // Someone replays the stolen first token...
        await Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken));

        // ...so even the legitimate newest token is now revoked.
        var legit = await Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(second.RefreshToken));
        await ExpectAsync(legit, HttpStatusCode.Unauthorized);

        var logged = await Factory.WithDbAsync(db => db.AuditLogs.AnyAsync(l => l.Action == AuditActions.RefreshTokenReuseDetected));
        Assert.True(logged);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var tokens = await LoginAsync(Users.FinanceEmployee);
        var client = Anonymous();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        await ExpectAsync(await client.PostAsJsonAsync("/api/auth/logout", new RefreshRequest(tokens.RefreshToken)), HttpStatusCode.NoContent);
        await ExpectAsync(await Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(tokens.RefreshToken)), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_tokens_are_stored_only_as_hashes()
    {
        var tokens = await LoginAsync(Users.RiskOfficer2);

        var storedPlain = await Factory.WithDbAsync(db => db.RefreshTokens.AnyAsync(t => t.TokenHash == tokens.RefreshToken));
        Assert.False(storedPlain);
    }
}

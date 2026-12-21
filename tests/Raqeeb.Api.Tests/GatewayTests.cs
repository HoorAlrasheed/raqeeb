using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Infrastructure;
using Raqeeb.Api.Tests.Infrastructure;

namespace Raqeeb.Api.Tests;

public class GatewayTests(RaqeebApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task A_valid_key_calls_the_tool_and_counts_the_call()
    {
        var tool = await ApprovedToolAsync();
        var key = await CreateKeyAsync(tool.Id, dailyLimit: 5);

        var response = await InvokeAsync(key.Key);

        await ExpectAsync(response, HttpStatusCode.OK);
        var result = await ReadAsync<InvokeResponse>(response);
        Assert.Equal(tool.Id, result.ToolId);
        Assert.Equal(1, result.UsedToday);
        Assert.Equal(4, result.RemainingToday);
    }

    [Fact]
    public async Task Keys_can_only_be_issued_for_approved_tools()
    {
        var tool = await RequestToolAsync();
        var lead = await SignInAsync(Users.FinanceLead);

        var response = await lead.PostAsJsonAsync($"/api/tools/{tool.Id}/keys", new CreateApiKeyRequest("Too early", 10, null), Json);

        await ExpectAsync(response, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_lead_cannot_issue_keys_for_another_departments_tool()
    {
        var tool = await ApprovedToolAsync();
        var hrLead = await SignInAsync(Users.HrLead);

        var response = await hrLead.PostAsJsonAsync($"/api/tools/{tool.Id}/keys", new CreateApiKeyRequest("Not mine", 10, null), Json);

        await ExpectAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task The_daily_limit_cannot_exceed_the_configured_maximum()
    {
        var tool = await ApprovedToolAsync();
        var lead = await SignInAsync(Users.FinanceLead);

        var response = await lead.PostAsJsonAsync($"/api/tools/{tool.Id}/keys", new CreateApiKeyRequest("Greedy", 1_000_000, null), Json);

        await ExpectAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task The_key_is_stored_only_as_a_hash_and_never_listed_again()
    {
        var tool = await ApprovedToolAsync();
        var key = await CreateKeyAsync(tool.Id);

        var stored = await Factory.WithDbAsync(db => db.ApiKeys.SingleAsync(k => k.Id == key.Id));
        Assert.NotEqual(key.Key, stored.KeyHash);
        Assert.Equal(SecretHasher.Hash(key.Key), stored.KeyHash);

        var lead = await SignInAsync(Users.FinanceLead);
        var listJson = await lead.GetStringAsync($"/api/tools/{tool.Id}/keys");
        Assert.DoesNotContain(key.Key, listJson);
        Assert.Contains(key.Prefix, listJson);
    }

    [Fact]
    public async Task Calls_beyond_the_daily_limit_get_429_with_retry_after()
    {
        var tool = await ApprovedToolAsync();
        var key = await CreateKeyAsync(tool.Id, dailyLimit: 3);

        for (var i = 0; i < 3; i++) await ExpectAsync(await InvokeAsync(key.Key), HttpStatusCode.OK);
        var fourth = await InvokeAsync(key.Key);

        await ExpectAsync(fourth, HttpStatusCode.TooManyRequests);
        Assert.True(fourth.Headers.RetryAfter?.Delta > TimeSpan.Zero);
    }

    [Fact]
    public async Task A_burst_of_simultaneous_calls_never_exceeds_the_limit()
    {
        const int limit = 5;
        const int calls = 25;
        var tool = await ApprovedToolAsync();
        var key = await CreateKeyAsync(tool.Id, dailyLimit: limit);

        var responses = await Task.WhenAll(Enumerable.Range(0, calls).Select(_ => InvokeAsync(key.Key)));

        Assert.Equal(limit, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(calls - limit, responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));

        var counted = await Factory.WithDbAsync(db => db.UsageRecords.Where(u => u.ApiKeyId == key.Id).SumAsync(u => u.Count));
        Assert.Equal(limit, counted);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("rqb_not-a-real-key")]
    public async Task Missing_or_unknown_keys_get_401(string? key)
    {
        await ExpectAsync(await InvokeAsync(key), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_revoked_key_stops_working_immediately()
    {
        var tool = await ApprovedToolAsync();
        var key = await CreateKeyAsync(tool.Id);
        await ExpectAsync(await InvokeAsync(key.Key), HttpStatusCode.OK);

        var lead = await SignInAsync(Users.FinanceLead);
        await ExpectAsync(await lead.DeleteAsync($"/api/keys/{key.Id}"), HttpStatusCode.NoContent);
        await ExpectAsync(await lead.DeleteAsync($"/api/keys/{key.Id}"), HttpStatusCode.NoContent);

        await ExpectAsync(await InvokeAsync(key.Key), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Key_list_shows_todays_usage()
    {
        var tool = await ApprovedToolAsync();
        var key = await CreateKeyAsync(tool.Id);
        await InvokeAsync(key.Key);
        await InvokeAsync(key.Key);

        var lead = await SignInAsync(Users.FinanceLead);
        var keys = await lead.GetFromJsonAsync<List<ApiKeyResponse>>($"/api/tools/{tool.Id}/keys", Json);

        var listed = Assert.Single(keys!, k => k.Id == key.Id);
        Assert.Equal(2, listed.UsedToday);
        Assert.True(listed.IsActive);
        Assert.NotNull(listed.LastUsedAt);
    }

    [Fact]
    public async Task An_empty_prompt_is_rejected()
    {
        var tool = await ApprovedToolAsync();
        var key = await CreateKeyAsync(tool.Id);

        await ExpectAsync(await InvokeAsync(key.Key, prompt: ""), HttpStatusCode.BadRequest);
    }
}

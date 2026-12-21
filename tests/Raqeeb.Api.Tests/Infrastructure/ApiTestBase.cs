using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;

namespace Raqeeb.Api.Tests.Infrastructure;

/// <summary>Shared helpers: sign in as a role, walk a tool through the workflow, read JSON.</summary>
public abstract class ApiTestBase(RaqeebApiFactory factory) : IClassFixture<RaqeebApiFactory>
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected RaqeebApiFactory Factory { get; } = factory;

    protected HttpClient Anonymous() => Factory.CreateClient();

    protected async Task<HttpClient> SignInAsync(string email)
    {
        var tokens = await LoginAsync(email);
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }

    protected async Task<TokenResponse> LoginAsync(string email, string password = RaqeebApiFactory.Password)
    {
        var response = await Anonymous().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        await ExpectAsync(response, HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<TokenResponse>(Json))!;
    }

    protected async Task<ToolDetailResponse> RequestToolAsync(
        string requester = Users.FinanceLead, bool personalData = false, string name = "Invoice Reader")
    {
        var client = await SignInAsync(requester);
        var response = await client.PostAsJsonAsync("/api/tools",
            new RequestToolRequest(name, "Acme AI", "Reads supplier invoices and extracts totals.", personalData), Json);
        await ExpectAsync(response, HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<ToolDetailResponse>(Json))!;
    }

    protected async Task<HttpResponseMessage> AssessAsync(int toolId, RiskLevel level, string officer = Users.RiskOfficer1)
    {
        var client = await SignInAsync(officer);
        return await client.PostAsJsonAsync($"/api/tools/{toolId}/assessment",
            new AssessToolRequest(level, "Assessed against the national AI risk framework."), Json);
    }

    protected async Task<HttpResponseMessage> ReviewAsync(int toolId, ReviewDecision decision, string officer)
    {
        var client = await SignInAsync(officer);
        return await client.PostAsJsonAsync($"/api/tools/{toolId}/reviews",
            new ReviewToolRequest(decision, "Reviewed."), Json);
    }

    /// <summary>Requests a tool and takes it all the way to Approved.</summary>
    protected async Task<ToolDetailResponse> ApprovedToolAsync(RiskLevel level = RiskLevel.Limited, string name = "Invoice Reader")
    {
        var tool = await RequestToolAsync(name: name);
        await ExpectAsync(await AssessAsync(tool.Id, level), HttpStatusCode.OK);
        await ExpectAsync(await ReviewAsync(tool.Id, ReviewDecision.Approve, Users.RiskOfficer1), HttpStatusCode.OK);

        if (level == RiskLevel.High)
        {
            await ExpectAsync(await ReviewAsync(tool.Id, ReviewDecision.Approve, Users.RiskOfficer2), HttpStatusCode.OK);
        }

        return tool;
    }

    protected async Task<ApiKeyCreatedResponse> CreateKeyAsync(int toolId, int dailyLimit = 100, string lead = Users.FinanceLead)
    {
        var client = await SignInAsync(lead);
        var response = await client.PostAsJsonAsync($"/api/tools/{toolId}/keys",
            new CreateApiKeyRequest("Finance automation", dailyLimit, null), Json);
        await ExpectAsync(response, HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<ApiKeyCreatedResponse>(Json))!;
    }

    protected Task<HttpResponseMessage> InvokeAsync(string? key, string prompt = "Total this invoice.")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/gateway/invoke")
        {
            Content = JsonContent.Create(new InvokeRequest(prompt), options: Json)
        };
        if (key is not null) request.Headers.Add("X-Api-Key", key);
        return Anonymous().SendAsync(request);
    }

    protected async Task<HttpResponseMessage> ReportIncidentAsync(int toolId, IncidentSeverity severity, string reporter = Users.FinanceEmployee)
    {
        var client = await SignInAsync(reporter);
        return await client.PostAsJsonAsync($"/api/tools/{toolId}/incidents",
            new ReportIncidentRequest(severity, IncidentCategory.Bias, "The tool rejected invoices from one supplier only."), Json);
    }

    protected async Task<ToolDetailResponse> GetToolAsync(int toolId, string as_ = Users.RiskOfficer1)
    {
        var client = await SignInAsync(as_);
        return (await client.GetFromJsonAsync<ToolDetailResponse>($"/api/tools/{toolId}", Json))!;
    }

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    /// <summary>Asserts the status code and, when it is wrong, shows the response body in the failure.</summary>
    protected static async Task ExpectAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode != expected)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.Fail($"Expected {(int)expected} {expected} but got {(int)response.StatusCode} {response.StatusCode}: {body}");
        }
    }
}

using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Tests.Infrastructure;

namespace Raqeeb.Api.Tests;

public class AuditAndDashboardTests(RaqeebApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Every_step_of_a_tools_life_is_in_the_audit_trail()
    {
        var tool = await ApprovedToolAsync(RiskLevel.High, name: "Audited Tool");
        var key = await CreateKeyAsync(tool.Id);
        await ReportIncidentAsync(tool.Id, IncidentSeverity.Critical);

        var auditor = await SignInAsync(Users.Auditor);
        var logs = await auditor.GetFromJsonAsync<PagedResponse<AuditLogResponse>>(
            $"/api/audit-logs?entityType=AiTool&entityId={tool.Id}&pageSize=100", Json);

        var actions = logs!.Items.Select(l => l.Action).ToList();
        Assert.Contains(AuditActions.ToolRequested, actions);
        Assert.Contains(AuditActions.ToolAssessed, actions);
        Assert.Equal(2, actions.Count(a => a == AuditActions.ToolReviewed));
        Assert.Contains(AuditActions.ToolApproved, actions);
        Assert.Contains(AuditActions.ToolSuspended, actions);

        var keyLog = await auditor.GetFromJsonAsync<PagedResponse<AuditLogResponse>>(
            $"/api/audit-logs?action={AuditActions.ApiKeyCreated}&entityId={key.Id}", Json);
        var entry = Assert.Single(keyLog!.Items);
        Assert.Equal(Users.FinanceLead, entry.ActorEmail);
        Assert.DoesNotContain(key.Key, entry.Details);
        Assert.False(string.IsNullOrEmpty(entry.CorrelationId));
    }

    [Fact]
    public async Task Audit_entries_carry_the_callers_correlation_id()
    {
        var lead = await SignInAsync(Users.FinanceLead);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/tools")
        {
            Content = JsonContent.Create(new RequestToolRequest("Traced Tool", "Acme AI", "A tool used to test request tracing.", false), options: Json)
        };
        request.Headers.Add("X-Correlation-Id", "trace-12345678");

        var response = await lead.SendAsync(request);

        await ExpectAsync(response, HttpStatusCode.Created);
        Assert.Equal("trace-12345678", response.Headers.GetValues("X-Correlation-Id").Single());
        var stored = await Factory.WithDbAsync(db => db.AuditLogs.AnyAsync(l => l.CorrelationId == "trace-12345678"));
        Assert.True(stored);
    }

    [Fact]
    public async Task Failed_sign_ins_are_audited()
    {
        await Anonymous().PostAsJsonAsync("/api/auth/login", new LoginRequest(Users.HrLead, "Wrong@Pass999"));

        var logged = await Factory.WithDbAsync(db => db.AuditLogs.AnyAsync(l =>
            l.Action == AuditActions.LoginFailed && l.ActorEmail == Users.HrLead));
        Assert.True(logged);
    }

    [Theory]
    [InlineData(Users.FinanceLead)]
    [InlineData(Users.FinanceEmployee)]
    [InlineData(Users.RiskOfficer1)]
    public async Task Only_auditors_and_admins_can_read_the_audit_trail(string email)
    {
        var client = await SignInAsync(email);

        await ExpectAsync(await client.GetAsync("/api/audit-logs"), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_audit_trail_cannot_be_changed_or_deleted()
    {
        await RequestToolAsync(name: "Immutable Check");

        var editError = await Record.ExceptionAsync(() => Factory.WithDbAsync(async db =>
        {
            var entry = await db.AuditLogs.FirstAsync();
            entry.Details = "rewritten history";
            return await db.SaveChangesAsync();
        }));

        var deleteError = await Record.ExceptionAsync(() => Factory.WithDbAsync(async db =>
        {
            db.AuditLogs.Remove(await db.AuditLogs.FirstAsync());
            return await db.SaveChangesAsync();
        }));

        Assert.IsType<InvalidOperationException>(editError);
        Assert.IsType<InvalidOperationException>(deleteError);
    }

    [Fact]
    public async Task Dashboard_summarizes_tools_incidents_keys_and_calls()
    {
        var tool = await ApprovedToolAsync(name: "Dashboard Tool");
        var key = await CreateKeyAsync(tool.Id);
        await InvokeAsync(key.Key);
        await RequestToolAsync(name: "Waiting Tool");
        await ReportIncidentAsync(tool.Id, IncidentSeverity.Medium);

        var admin = await SignInAsync(Users.Admin);
        var dashboard = await admin.GetFromJsonAsync<DashboardResponse>("/api/dashboard", Json);

        Assert.True(dashboard!.ToolsByStatus["Approved"] >= 1);
        Assert.True(dashboard.ToolsByStatus["PendingReview"] >= 1);
        Assert.Equal(4, dashboard.ToolsByStatus.Count);
        Assert.True(dashboard.OpenIncidentsBySeverity["Medium"] >= 1);
        Assert.True(dashboard.ActiveApiKeys >= 1);
        Assert.True(dashboard.GatewayCallsToday >= 1);
    }

    [Fact]
    public async Task Employees_cannot_see_the_dashboard()
    {
        var employee = await SignInAsync(Users.FinanceEmployee);

        await ExpectAsync(await employee.GetAsync("/api/dashboard"), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        var response = await Anonymous().GetAsync("/health");

        await ExpectAsync(response, HttpStatusCode.OK);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Admin_can_add_a_department_but_not_a_duplicate()
    {
        var admin = await SignInAsync(Users.Admin);

        await ExpectAsync(await admin.PostAsJsonAsync("/api/departments", new CreateDepartmentRequest("Procurement"), Json), HttpStatusCode.Created);
        await ExpectAsync(await admin.PostAsJsonAsync("/api/departments", new CreateDepartmentRequest("Procurement"), Json), HttpStatusCode.Conflict);

        var all = await admin.GetFromJsonAsync<List<DepartmentResponse>>("/api/departments", Json);
        Assert.Contains(all!, d => d.Name == "Procurement");
    }
}

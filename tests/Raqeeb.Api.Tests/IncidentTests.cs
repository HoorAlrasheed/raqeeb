using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Services;
using Raqeeb.Api.Tests.Infrastructure;

namespace Raqeeb.Api.Tests;

public class IncidentTests(RaqeebApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task A_critical_incident_suspends_the_tool_and_blocks_the_gateway()
    {
        var tool = await ApprovedToolAsync();
        var key = await CreateKeyAsync(tool.Id);

        var response = await ReportIncidentAsync(tool.Id, IncidentSeverity.Critical);

        await ExpectAsync(response, HttpStatusCode.Created);
        Assert.True((await ReadAsync<IncidentResponse>(response)).SuspendedTool);
        Assert.Equal(ToolStatus.Suspended, (await GetToolAsync(tool.Id)).Status);
        await ExpectAsync(await InvokeAsync(key.Key), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task High_incidents_suspend_the_tool_once_three_are_open()
    {
        var tool = await ApprovedToolAsync();

        var first = await ReadAsync<IncidentResponse>(await ReportIncidentAsync(tool.Id, IncidentSeverity.High));
        var second = await ReadAsync<IncidentResponse>(await ReportIncidentAsync(tool.Id, IncidentSeverity.High));
        var third = await ReadAsync<IncidentResponse>(await ReportIncidentAsync(tool.Id, IncidentSeverity.High));

        Assert.False(first.SuspendedTool);
        Assert.False(second.SuspendedTool);
        Assert.True(third.SuspendedTool);
    }

    [Fact]
    public async Task Low_and_medium_incidents_never_suspend_a_tool()
    {
        var tool = await ApprovedToolAsync();

        for (var i = 0; i < 4; i++)
        {
            await ReportIncidentAsync(tool.Id, IncidentSeverity.Medium);
            await ReportIncidentAsync(tool.Id, IncidentSeverity.Low);
        }

        Assert.Equal(ToolStatus.Approved, (await GetToolAsync(tool.Id)).Status);
    }

    [Fact]
    public async Task A_suspended_tool_comes_back_only_after_its_serious_incidents_are_resolved()
    {
        var tool = await ApprovedToolAsync();
        var key = await CreateKeyAsync(tool.Id);
        var incident = await ReadAsync<IncidentResponse>(await ReportIncidentAsync(tool.Id, IncidentSeverity.Critical));
        var officer = await SignInAsync(Users.RiskOfficer1);

        await ExpectAsync(await officer.PostAsync($"/api/tools/{tool.Id}/reinstatement", null), HttpStatusCode.Conflict);

        var resolved = await officer.PostAsJsonAsync($"/api/incidents/{incident.Id}/resolution",
            new ResolveIncidentRequest("Vendor fixed the model and we re-tested it."), Json);
        await ExpectAsync(resolved, HttpStatusCode.OK);
        Assert.Equal(IncidentStatus.Resolved, (await ReadAsync<IncidentResponse>(resolved)).Status);

        await ExpectAsync(await officer.PostAsync($"/api/tools/{tool.Id}/reinstatement", null), HttpStatusCode.OK);
        await ExpectAsync(await InvokeAsync(key.Key), HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_incident_cannot_be_resolved_twice()
    {
        var tool = await ApprovedToolAsync();
        var incident = await ReadAsync<IncidentResponse>(await ReportIncidentAsync(tool.Id, IncidentSeverity.Low));
        var officer = await SignInAsync(Users.RiskOfficer1);
        var request = new ResolveIncidentRequest("Confirmed and fixed with the vendor.");

        await ExpectAsync(await officer.PostAsJsonAsync($"/api/incidents/{incident.Id}/resolution", request, Json), HttpStatusCode.OK);
        await ExpectAsync(await officer.PostAsJsonAsync($"/api/incidents/{incident.Id}/resolution", request, Json), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Incidents_cannot_be_reported_on_tools_that_are_not_in_use()
    {
        var tool = await RequestToolAsync();

        await ExpectAsync(await ReportIncidentAsync(tool.Id, IncidentSeverity.High), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Auditors_are_read_only_and_cannot_report_incidents()
    {
        var tool = await ApprovedToolAsync();

        await ExpectAsync(await ReportIncidentAsync(tool.Id, IncidentSeverity.Low, Users.Auditor), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Each_severity_gets_its_own_deadline()
    {
        var tool = await ApprovedToolAsync();

        var low = await ReadAsync<IncidentResponse>(await ReportIncidentAsync(tool.Id, IncidentSeverity.Low));
        var critical = await ReadAsync<IncidentResponse>(await ReportIncidentAsync(tool.Id, IncidentSeverity.Critical));

        Assert.Equal(TimeSpan.FromHours(168), low.DueAt - low.CreatedAt);
        Assert.Equal(TimeSpan.FromHours(4), critical.DueAt - critical.CreatedAt);
    }

    [Fact]
    public async Task The_monitor_flags_incidents_that_passed_their_deadline_once()
    {
        var tool = await ApprovedToolAsync();
        var incident = await ReadAsync<IncidentResponse>(await ReportIncidentAsync(tool.Id, IncidentSeverity.Medium));

        var beforeDeadline = await Factory.WithServiceAsync<IncidentService, int>(s => s.FlagOverdueAsync(incident.DueAt.AddMinutes(-1), default));
        var afterDeadline = await Factory.WithServiceAsync<IncidentService, int>(s => s.FlagOverdueAsync(incident.DueAt.AddMinutes(1), default));
        var runAgain = await Factory.WithServiceAsync<IncidentService, int>(s => s.FlagOverdueAsync(incident.DueAt.AddMinutes(2), default));

        Assert.Equal(0, beforeDeadline);
        Assert.True(afterDeadline >= 1);
        Assert.Equal(0, runAgain);

        var flagged = await Factory.WithDbAsync(db => db.Incidents.SingleAsync(i => i.Id == incident.Id));
        Assert.True(flagged.IsOverdue);

        var officer = await SignInAsync(Users.RiskOfficer1);
        var overdue = await officer.GetFromJsonAsync<PagedResponse<IncidentResponse>>("/api/incidents?overdue=true&pageSize=100", Json);
        Assert.Contains(overdue!.Items, i => i.Id == incident.Id);
    }
}

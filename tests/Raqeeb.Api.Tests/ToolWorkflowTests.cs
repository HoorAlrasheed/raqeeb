using System.Net;
using System.Net.Http.Json;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Tests.Infrastructure;

namespace Raqeeb.Api.Tests;

public class ToolWorkflowTests(RaqeebApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task A_requested_tool_starts_pending_review_in_the_requesters_department()
    {
        var tool = await RequestToolAsync();

        Assert.Equal(ToolStatus.PendingReview, tool.Status);
        Assert.Equal("Finance", tool.Department);
        Assert.Null(tool.RiskLevel);
    }

    [Fact]
    public async Task Employees_cannot_request_tools()
    {
        var employee = await SignInAsync(Users.FinanceEmployee);

        var response = await employee.PostAsJsonAsync("/api/tools",
            new RequestToolRequest("Shadow AI", "Unknown", "Something nobody approved yet.", false), Json);

        await ExpectAsync(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_limited_risk_tool_is_approved_after_one_review()
    {
        var tool = await RequestToolAsync();
        await ExpectAsync(await AssessAsync(tool.Id, RiskLevel.Limited), HttpStatusCode.OK);

        var review = await ReviewAsync(tool.Id, ReviewDecision.Approve, Users.RiskOfficer1);

        await ExpectAsync(review, HttpStatusCode.OK);
        var approved = await ReadAsync<ToolDetailResponse>(review);
        Assert.Equal(ToolStatus.Approved, approved.Status);
        Assert.Equal(1, approved.ApprovalsRequired);
        Assert.NotNull(approved.DecidedAt);
    }

    [Fact]
    public async Task A_high_risk_tool_needs_two_different_officers()
    {
        var tool = await RequestToolAsync();
        await AssessAsync(tool.Id, RiskLevel.High);

        var afterFirst = await ReadAsync<ToolDetailResponse>(await ReviewAsync(tool.Id, ReviewDecision.Approve, Users.RiskOfficer1));
        Assert.Equal(ToolStatus.PendingReview, afterFirst.Status);
        Assert.Equal(1, afterFirst.ApprovalsReceived);
        Assert.Equal(2, afterFirst.ApprovalsRequired);

        var afterSecond = await ReadAsync<ToolDetailResponse>(await ReviewAsync(tool.Id, ReviewDecision.Approve, Users.RiskOfficer2));
        Assert.Equal(ToolStatus.Approved, afterSecond.Status);
        Assert.Equal(2, afterSecond.Reviews.Count);
    }

    [Fact]
    public async Task The_same_officer_cannot_review_a_tool_twice()
    {
        var tool = await RequestToolAsync();
        await AssessAsync(tool.Id, RiskLevel.High);
        await ReviewAsync(tool.Id, ReviewDecision.Approve, Users.RiskOfficer1);

        var again = await ReviewAsync(tool.Id, ReviewDecision.Approve, Users.RiskOfficer1);

        await ExpectAsync(again, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task One_rejection_is_final()
    {
        var tool = await RequestToolAsync();
        await AssessAsync(tool.Id, RiskLevel.High);
        await ReviewAsync(tool.Id, ReviewDecision.Approve, Users.RiskOfficer1);

        var rejected = await ReadAsync<ToolDetailResponse>(await ReviewAsync(tool.Id, ReviewDecision.Reject, Users.RiskOfficer2));

        Assert.Equal(ToolStatus.Rejected, rejected.Status);
        await ExpectAsync(await AssessAsync(tool.Id, RiskLevel.Limited), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Unacceptable_risk_is_rejected_automatically()
    {
        var tool = await RequestToolAsync();

        var assessed = await ReadAsync<ToolDetailResponse>(await AssessAsync(tool.Id, RiskLevel.Unacceptable));

        Assert.Equal(ToolStatus.Rejected, assessed.Status);
        await ExpectAsync(await ReviewAsync(tool.Id, ReviewDecision.Approve, Users.RiskOfficer1), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_tool_that_handles_personal_data_cannot_be_rated_minimal_risk()
    {
        var tool = await RequestToolAsync(personalData: true);

        var response = await AssessAsync(tool.Id, RiskLevel.Minimal);

        await ExpectAsync(response, HttpStatusCode.BadRequest);
        var problem = await ReadAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>(response);
        Assert.Contains("RiskLevel", problem.Errors.Keys);
    }

    [Fact]
    public async Task A_tool_must_be_assessed_before_it_is_reviewed()
    {
        var tool = await RequestToolAsync();

        var response = await ReviewAsync(tool.Id, ReviewDecision.Approve, Users.RiskOfficer1);

        await ExpectAsync(response, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Officers_cannot_assess_or_review_a_tool_they_requested()
    {
        var tool = await RequestToolAsync(requester: Users.RiskOfficer1, name: "Policy Summarizer");

        await ExpectAsync(await AssessAsync(tool.Id, RiskLevel.Limited, Users.RiskOfficer1), HttpStatusCode.Forbidden);

        await ExpectAsync(await AssessAsync(tool.Id, RiskLevel.Limited, Users.RiskOfficer2), HttpStatusCode.OK);
        await ExpectAsync(await ReviewAsync(tool.Id, ReviewDecision.Approve, Users.RiskOfficer1), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Department_leads_only_see_their_own_departments_tools()
    {
        var financeTool = await RequestToolAsync(requester: Users.FinanceLead, name: "Budget Forecaster");
        var hrLead = await SignInAsync(Users.HrLead);

        await ExpectAsync(await hrLead.GetAsync($"/api/tools/{financeTool.Id}"), HttpStatusCode.NotFound);

        var list = await hrLead.GetFromJsonAsync<PagedResponse<ToolSummaryResponse>>("/api/tools?pageSize=100", Json);
        Assert.DoesNotContain(list!.Items, t => t.Id == financeTool.Id);
        Assert.All(list.Items, t => Assert.Equal("Human Resources", t.Department));
    }

    [Fact]
    public async Task Risk_officers_see_every_departments_tools()
    {
        var financeTool = await RequestToolAsync(requester: Users.FinanceLead, name: "Expense Checker");
        var hrTool = await RequestToolAsync(requester: Users.HrLead, name: "Leave Planner");
        var officer = await SignInAsync(Users.RiskOfficer1);

        var list = await officer.GetFromJsonAsync<PagedResponse<ToolSummaryResponse>>("/api/tools?pageSize=100", Json);

        Assert.Contains(list!.Items, t => t.Id == financeTool.Id);
        Assert.Contains(list.Items, t => t.Id == hrTool.Id);
    }

    [Fact]
    public async Task Tool_list_filters_and_pages()
    {
        for (var i = 1; i <= 3; i++) await RequestToolAsync(name: $"Paging Tool {i}");
        var officer = await SignInAsync(Users.RiskOfficer1);

        var page = await officer.GetFromJsonAsync<PagedResponse<ToolSummaryResponse>>(
            "/api/tools?search=Paging%20Tool&status=PendingReview&page=2&pageSize=2", Json);

        Assert.Equal(3, page!.TotalItems);
        Assert.Equal(2, page.TotalPages);
        Assert.Single(page.Items);
        Assert.True(page.HasPrevious);
        Assert.False(page.HasNext);
    }

    [Theory]
    [InlineData("/api/tools?page=0")]
    [InlineData("/api/tools?pageSize=500")]
    [InlineData("/api/tools?status=Dancing")]
    public async Task Bad_query_parameters_return_400(string url)
    {
        var officer = await SignInAsync(Users.RiskOfficer1);

        await ExpectAsync(await officer.GetAsync(url), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Missing_or_too_short_fields_return_a_validation_problem()
    {
        var lead = await SignInAsync(Users.FinanceLead);

        var response = await lead.PostAsJsonAsync("/api/tools", new { name = "X", vendor = "", purpose = "short" }, Json);

        await ExpectAsync(response, HttpStatusCode.BadRequest);
        var problem = await ReadAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>(response);
        Assert.Contains("Name", problem.Errors.Keys);
        Assert.Contains("Vendor", problem.Errors.Keys);
        Assert.Contains("Purpose", problem.Errors.Keys);
    }

    [Fact]
    public async Task Unknown_tool_returns_404_problem_details()
    {
        var officer = await SignInAsync(Users.RiskOfficer1);

        var response = await officer.GetAsync("/api/tools/999999");

        await ExpectAsync(response, HttpStatusCode.NotFound);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}

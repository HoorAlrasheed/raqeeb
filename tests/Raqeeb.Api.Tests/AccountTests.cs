using System.Net;
using System.Net.Http.Json;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Tests.Infrastructure;

namespace Raqeeb.Api.Tests;

public class AccountTests(RaqeebApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Admin_creates_an_account_that_can_then_sign_in()
    {
        var admin = await SignInAsync(Users.Admin);

        var response = await admin.PostAsJsonAsync("/api/accounts",
            new CreateAccountRequest("Sara Analyst", "sara@raqeeb.test", RaqeebApiFactory.Password, AppRoles.Employee, 2), Json);

        await ExpectAsync(response, HttpStatusCode.Created);
        var account = await ReadAsync<AccountResponse>(response);
        Assert.Equal("Human Resources", account.DepartmentName);

        var tokens = await LoginAsync("sara@raqeeb.test");
        Assert.Equal(AppRoles.Employee, tokens.Role);
    }

    [Fact]
    public async Task Only_the_platform_admin_can_create_accounts()
    {
        var lead = await SignInAsync(Users.FinanceLead);

        var response = await lead.PostAsJsonAsync("/api/accounts",
            new CreateAccountRequest("Sneaky", "sneaky@raqeeb.test", RaqeebApiFactory.Password, AppRoles.PlatformAdmin, null), Json);

        await ExpectAsync(response, HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(AppRoles.Employee, null)]
    [InlineData(AppRoles.DepartmentLead, null)]
    [InlineData(AppRoles.Auditor, 1)]
    [InlineData(AppRoles.PlatformAdmin, 1)]
    [InlineData("SUPER_USER", null)]
    public async Task Role_and_department_must_fit_together(string role, int? departmentId)
    {
        var admin = await SignInAsync(Users.Admin);

        var response = await admin.PostAsJsonAsync("/api/accounts",
            new CreateAccountRequest("Mismatch", $"{Guid.NewGuid():N}@raqeeb.test", RaqeebApiFactory.Password, role, departmentId), Json);

        await ExpectAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Weak_passwords_are_rejected_with_the_reasons()
    {
        var admin = await SignInAsync(Users.Admin);

        var response = await admin.PostAsJsonAsync("/api/accounts",
            new CreateAccountRequest("Weak", "weak@raqeeb.test", "short", AppRoles.Employee, 1), Json);

        await ExpectAsync(response, HttpStatusCode.BadRequest);
        var problem = await ReadAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>(response);
        Assert.NotEmpty(problem.Errors["Password"]);
    }

    [Fact]
    public async Task The_same_email_cannot_be_registered_twice()
    {
        var admin = await SignInAsync(Users.Admin);
        var request = new CreateAccountRequest("Twice", "twice@raqeeb.test", RaqeebApiFactory.Password, AppRoles.Employee, 1);

        await ExpectAsync(await admin.PostAsJsonAsync("/api/accounts", request, Json), HttpStatusCode.Created);
        await ExpectAsync(await admin.PostAsJsonAsync("/api/accounts", request, Json), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Me_returns_the_signed_in_account()
    {
        var client = await SignInAsync(Users.FinanceEmployee);

        var me = await client.GetFromJsonAsync<AccountResponse>("/api/accounts/me", Json);

        Assert.Equal(Users.FinanceEmployee, me!.Email);
        Assert.Equal("Finance", me.DepartmentName);
    }

    [Fact]
    public async Task Data_export_contains_the_persons_own_activity_and_is_itself_audited()
    {
        var tool = await RequestToolAsync(requester: Users.HrLead, name: "CV Screener");
        var hrLead = await SignInAsync(Users.HrLead);

        var export = await hrLead.GetFromJsonAsync<PersonalDataExport>("/api/accounts/me/data-export", Json);

        Assert.Equal(Users.HrLead, export!.Profile.Email);
        Assert.Contains(export.ToolsRequested, t => t.Id == tool.Id);
        Assert.Contains(export.MyActivity, a => a.Action == AuditActions.ToolRequested);
        Assert.All(export.MyActivity, a => Assert.Equal(Users.HrLead, a.ActorEmail));
    }
}

using Raqeeb.Api.Data;
using Raqeeb.Api.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddRaqeebOptions(builder.Configuration)
    .AddRaqeebDatabase()
    .AddRaqeebSecurity()
    .AddRaqeebApi()
    .AddRaqeebServices();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options => options.WithTitle("Raqeeb API"));
}

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync();
}

app.Run();

/// <summary>Exposed so the integration tests can start the API in memory.</summary>
public partial class Program;

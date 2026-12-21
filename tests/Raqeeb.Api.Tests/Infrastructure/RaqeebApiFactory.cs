using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Raqeeb.Api.Data;

namespace Raqeeb.Api.Tests.Infrastructure;

/// <summary>
/// Starts the real API in memory against its own throwaway SQLite database, with demo accounts
/// seeded. Every test class gets a fresh database, so tests never depend on each other's data.
/// </summary>
public class RaqeebApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@raqeeb.test";
    public const string Password = "Test@Pass123";

    private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"raqeeb-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = $"Data Source={databasePath}",
            ["Database:MigrateOnStartup"] = "true",
            ["Jwt:SigningKey"] = "integration-tests-signing-key-0123456789abcdef",
            ["Seed:AdminEmail"] = AdminEmail,
            ["Seed:AdminPassword"] = Password,
            ["Seed:DemoUsers"] = "true",
            ["Seed:DemoPassword"] = Password,
            ["IncidentSla:MonitorEnabled"] = "false",
            ["LoginRateLimit:PermitLimit"] = "10000"
        }).AddInMemoryCollection(ExtraSettings));
    }

    /// <summary>Lets a test class override settings, for example to test a stricter limit.</summary>
    protected virtual IDictionary<string, string?> ExtraSettings => new Dictionary<string, string?>();

    /// <summary>Runs code against the database directly, to check what the API really stored.</summary>
    public async Task<T> WithDbAsync<T>(Func<RaqeebDbContext, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<RaqeebDbContext>());
    }

    public async Task<T> WithServiceAsync<TService, T>(Func<TService, Task<T>> work) where TService : notnull
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var file in new[] { databasePath, databasePath + "-wal", databasePath + "-shm" })
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }
}

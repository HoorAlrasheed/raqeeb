using System.Net;
using System.Net.Http.Json;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Tests.Infrastructure;

namespace Raqeeb.Api.Tests;

public sealed class StrictLoginLimitFactory : RaqeebApiFactory
{
    protected override IDictionary<string, string?> ExtraSettings => new Dictionary<string, string?>
    {
        ["LoginRateLimit:PermitLimit"] = "3",
        ["LoginRateLimit:WindowSeconds"] = "60"
    };
}

public class RateLimitTests(StrictLoginLimitFactory factory) : IClassFixture<StrictLoginLimitFactory>
{
    [Fact]
    public async Task Sign_in_attempts_beyond_the_limit_get_429()
    {
        var client = factory.CreateClient();
        var attempt = new LoginRequest("nobody@raqeeb.test", "Wrong@Pass123");

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
        {
            statuses.Add((await client.PostAsJsonAsync("/api/auth/login", attempt)).StatusCode);
        }

        Assert.Equal(3, statuses.Count(s => s == HttpStatusCode.Unauthorized));
        Assert.Equal(2, statuses.Count(s => s == HttpStatusCode.TooManyRequests));
    }
}

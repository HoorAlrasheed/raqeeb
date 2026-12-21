using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raqeeb.Api.BackgroundJobs;
using Raqeeb.Api.Data;
using Raqeeb.Api.Models;
using Raqeeb.Api.Options;
using Raqeeb.Api.Services;

namespace Raqeeb.Api.Infrastructure;

/// <summary>Keeps Program.cs short: each concern registers its services here.</summary>
public static class ServiceRegistration
{
    public static IServiceCollection AddRaqeebOptions(this IServiceCollection services, IConfiguration config)
    {
        // Bad settings stop the app at startup with a clear message, instead of failing later.
        services.AddOptions<JwtOptions>().Bind(config.GetSection(JwtOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<GovernanceOptions>().Bind(config.GetSection(GovernanceOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<IncidentSlaOptions>().Bind(config.GetSection(IncidentSlaOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<LoginRateLimitOptions>().Bind(config.GetSection(LoginRateLimitOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<SeedOptions>().Bind(config.GetSection(SeedOptions.SectionName));
        return services;
    }

    public static IServiceCollection AddRaqeebDatabase(this IServiceCollection services)
    {
        // Read the connection string when the context is built, not now, so any later
        // configuration source (environment variables, test settings) is respected.
        services.AddDbContext<RaqeebDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("Default")
                ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
            options.UseSqlite(connectionString);
        });
        services.AddHealthChecks().AddDbContextCheck<RaqeebDbContext>("database");
        return services;
    }

    public static IServiceCollection AddRaqeebSecurity(this IServiceCollection services)
    {
        // Identity without its cookie sign-in: this API authenticates with JWT bearer tokens only.
        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<RaqeebDbContext>()
            .AddSignInManager();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Configured through options so the signing key is read from the final configuration.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwt) =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = TokenService.ValidationParameters(jwt.Value);
                options.Events = new JwtBearerEvents
                {
                    // Answer 401 and 403 with problem details, like every other error.
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        await WriteProblemAsync(context.HttpContext, StatusCodes.Status401Unauthorized,
                            "Unauthorized", "Sign in and send a valid access token.");
                    },
                    OnForbidden = context => WriteProblemAsync(context.HttpContext, StatusCodes.Status403Forbidden,
                        "Forbidden", "Your role isn't allowed to do this.")
                };
            });

        services.AddAuthorization();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(LoginRateLimitOptions.PolicyName, httpContext =>
            {
                var limits = httpContext.RequestServices.GetRequiredService<IOptions<LoginRateLimitOptions>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.PermitLimit,
                        Window = TimeSpan.FromSeconds(limits.WindowSeconds),
                        QueueLimit = 0
                    });
            });
            options.OnRejected = (context, _) => new ValueTask(WriteProblemAsync(context.HttpContext,
                StatusCodes.Status429TooManyRequests, "Too many attempts", "Too many sign-in attempts. Wait a minute and try again."));
        });

        return services;
    }

    public static IServiceCollection AddRaqeebApi(this IServiceCollection services)
    {
        services.AddControllers()
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = context =>
            {
                context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
                if (context.HttpContext.Items[CorrelationIdMiddleware.ItemKey] is string correlationId)
                {
                    context.ProblemDetails.Extensions["correlationId"] = correlationId;
                }
            });
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddOpenApi(options => options.AddDocumentTransformer<SecuritySchemeTransformer>());
        return services;
    }

    public static IServiceCollection AddRaqeebServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();

        services.AddScoped<AuditService>();
        services.AddScoped<TokenService>();
        services.AddScoped<AccountService>();
        services.AddScoped<DepartmentService>();
        services.AddScoped<ToolService>();
        services.AddScoped<ApiKeyService>();
        services.AddScoped<GatewayService>();
        services.AddScoped<IncidentService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<DatabaseSeeder>();

        services.AddHostedService<IncidentDeadlineMonitor>();
        return services;
    }

    private static async Task WriteProblemAsync(HttpContext httpContext, int status, string title, string detail)
    {
        httpContext.Response.StatusCode = status;
        var problems = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = detail }
        });
    }
}

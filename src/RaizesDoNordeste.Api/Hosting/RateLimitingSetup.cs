using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using RaizesDoNordeste.Api.ErrorHandling;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Infrastructure.Security;

namespace RaizesDoNordeste.Api.Hosting;

public static class RateLimitingSetup
{
    public const string LoginPolicy = "login";

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection(RateLimitingSettings.SectionName).Get<RateLimitingSettings>() ?? new RateLimitingSettings();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteRejectionAsync;
            options.AddPolicy(LoginPolicy, context => settings.Enabled
                ? RateLimitPartition.GetFixedWindowLimiter(
                    "login:" + ClientAddress(context),
                    _ => Window(settings.LoginPermitLimit, settings.LoginWindowSeconds))
                : RateLimitPartition.GetNoLimiter("login"));
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => settings.Enabled
                ? RateLimitPartition.GetFixedWindowLimiter(
                    PartitionKey(context),
                    _ => Window(settings.GlobalPermitLimit, settings.GlobalWindowSeconds))
                : RateLimitPartition.GetNoLimiter("global"));
        });
        return services;
    }

    private static FixedWindowRateLimiterOptions Window(int permitLimit, int windowSeconds) => new()
    {
        PermitLimit = Math.Max(1, permitLimit),
        Window = TimeSpan.FromSeconds(Math.Max(1, windowSeconds)),
        QueueLimit = 0,
        AutoReplenishment = true
    };

    private static string PartitionKey(HttpContext context)
    {
        var subject = context.User.FindFirst(AppClaimTypes.Subject)?.Value;
        return subject is null ? "ip:" + ClientAddress(context) : "user:" + subject;
    }

    private static string ClientAddress(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            httpContext.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        var problem = ApiProblems.Create(StatusCodes.Status429TooManyRequests, ErrorCodes.RateLimitExceeded, "Too many requests. Retry later.");
        await httpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem
        });
    }
}

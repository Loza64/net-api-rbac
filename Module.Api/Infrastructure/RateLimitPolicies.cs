using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

namespace Module.Api.Infrastructure;

public static class RateLimitPolicies
{
    public const string Auth = "auth";
    public const string Session = "session";
    public const string Uploads = "uploads";

    public static IServiceCollection AddRateLimitPolicies(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteTooManyRequestsAsync;
            options.AddPolicy(Auth, context => PerMinute(ClientIp(context), 10));
            options.AddPolicy(Session, context => PerMinute(ClientIp(context), 60));
            options.AddPolicy(Uploads, context => PerMinute(context.User.FindFirst("sub")?.Value ?? ClientIp(context), 20));
        });

    private static RateLimitPartition<string> PerMinute(string key, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });

    private static string ClientIp(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static ValueTask WriteTooManyRequestsAsync(OnRejectedContext context, CancellationToken _)
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        return new ValueTask(ErrorResponseWriter.WriteAsync(context.HttpContext, StatusCodes.Status429TooManyRequests));
    }
}

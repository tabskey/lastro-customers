using System.Threading.RateLimiting;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Customers.Api.Infrastructure.RateLimiting;

public static class RateLimitPolicies
{
    public const string Register = "register";
    public const string Login = "login";
    public const string Refresh = "refresh";

    public static RateLimitPartition<string> LoginPartition(HttpContext context, LoginRateLimitOptions options) =>
        RateLimitPartition.GetSlidingWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = options.PermitLimit,
                Window = TimeSpan.FromSeconds(options.WindowSeconds),
                SegmentsPerWindow = options.SegmentsPerWindow,
                QueueLimit = 0,
            });

    public static RateLimitPartition<string> RefreshPartition(HttpContext context, RefreshRateLimitOptions options) =>
        RateLimitPartition.GetSlidingWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = options.PermitLimit,
                Window = TimeSpan.FromSeconds(options.WindowSeconds),
                SegmentsPerWindow = options.SegmentsPerWindow,
                QueueLimit = 0,
            });

    public static RateLimitPartition<string> RegisterPartition(HttpContext context, RegisterRateLimitOptions options) =>
        RateLimitPartition.GetSlidingWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = options.PermitLimit,
                Window = TimeSpan.FromSeconds(options.WindowSeconds),
                SegmentsPerWindow = options.SegmentsPerWindow,
                QueueLimit = 0,
            });

    // SlidingWindowRateLimiter provides no RetryAfter metadata; a full window is the only wait guaranteed to free a permit.
    public static Func<OnRejectedContext, CancellationToken, ValueTask> OnRejected(int fallbackRetryAfterSeconds) =>
        async (context, ct) =>
        {
            var response = context.HttpContext.Response;
            response.StatusCode = StatusCodes.Status429TooManyRequests;
            var seconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
                : fallbackRetryAfterSeconds;
            response.Headers.RetryAfter = seconds.ToString();

            await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Type = "https://tools.ietf.org/html/rfc6585#section-4",
                        Title = "Muitas requisições. Tente novamente mais tarde.",
                    },
                });
        };
}

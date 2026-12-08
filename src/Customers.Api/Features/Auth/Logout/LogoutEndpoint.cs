using Customers.Api.Infrastructure.RateLimiting;

namespace Customers.Api.Features.Auth.Logout;

public static class LogoutEndpoint
{
    public static IEndpointRouteBuilder MapLogout(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/auth/logout", async (LogoutHandler handler, HttpContext http, CancellationToken ct) =>
            {
                await handler.HandleAsync(http.Request.Cookies[RefreshCookie.Name], ct);
                RefreshCookie.Delete(http.Response);
                return Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(RateLimitPolicies.Refresh);
        return app;
    }
}

using Customers.Api.Infrastructure.RateLimiting;

namespace Customers.Api.Features.Auth.Refresh;

public static class RefreshEndpoint
{
    public static IEndpointRouteBuilder MapRefresh(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/auth/refresh", async (RefreshHandler handler, HttpContext http, CancellationToken ct) =>
            {
                switch (await handler.HandleAsync(http.Request.Cookies[RefreshCookie.Name], ct))
                {
                    case RefreshResult.Success ok:
                        RefreshCookie.Append(http.Response, ok.RefreshToken, ok.RefreshExpiresAt);
                        return Results.Ok(new { accessToken = ok.AccessToken, tokenType = "Bearer", expiresIn = ok.ExpiresInSeconds });
                    default:
                        RefreshCookie.Delete(http.Response);
                        return Results.Problem(statusCode: StatusCodes.Status401Unauthorized,
                            title: "Sessão expirada. Faça login novamente.");
                }
            })
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(RateLimitPolicies.Refresh);
        return app;
    }
}

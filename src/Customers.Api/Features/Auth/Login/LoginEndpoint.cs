using Customers.Api.Infrastructure.RateLimiting;

using Microsoft.AspNetCore.Mvc;

namespace Customers.Api.Features.Auth.Login;

public static class LoginEndpoint
{
    public static IEndpointRouteBuilder MapLogin(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/auth/login", async (LoginRequest request, LoginHandler handler, HttpContext http,
                CancellationToken ct) =>
            {
                switch (await handler.HandleAsync(request, ct))
                {
                    case LoginResult.Success ok:
                        RefreshCookie.Append(http.Response, ok.RefreshToken, ok.RefreshExpiresAt);
                        return Results.Ok(new { accessToken = ok.AccessToken, tokenType = "Bearer", expiresIn = ok.ExpiresInSeconds });
                    default:
                        return Results.Problem(statusCode: StatusCodes.Status401Unauthorized,
                            title: "Credenciais inválidas.");
                }
            })
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithMetadata(new RequestSizeLimitAttribute(16 * 1024))
            .RequireRateLimiting(RateLimitPolicies.Login);
        return app;
    }
}

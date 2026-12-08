namespace Customers.Api.Features.Auth.Login;

public abstract record LoginResult
{
    public sealed record Success(string AccessToken, int ExpiresInSeconds, string RefreshToken,
        DateTimeOffset RefreshExpiresAt) : LoginResult;

    public sealed record Unauthorized : LoginResult;
}

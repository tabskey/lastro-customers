namespace Customers.Api.Features.Auth.Refresh;

public abstract record RefreshResult
{
    public sealed record Success(string AccessToken, int ExpiresInSeconds, string RefreshToken,
        DateTimeOffset RefreshExpiresAt) : RefreshResult;

    public sealed record Unauthorized : RefreshResult;
}

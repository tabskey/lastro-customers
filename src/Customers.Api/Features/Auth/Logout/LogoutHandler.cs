using Customers.Api.Domain;
using Customers.Api.Infrastructure.Security;

namespace Customers.Api.Features.Auth.Logout;

public class LogoutHandler(IRefreshTokenRepository refreshTokens, TimeProvider time, ILogger<LogoutHandler> logger)
{
    public async Task HandleAsync(string? rawToken, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(rawToken))
            return;

        var token = await refreshTokens.GetByHashAsync(RefreshTokenHashing.Hash(rawToken), ct);
        if (token is null)
            return;

        await refreshTokens.RevokeFamilyAsync(token.FamilyId, time.GetUtcNow(), ct);
        logger.LogInformation("Logout for customer {CustomerId}", token.CustomerId);
    }
}

using Customers.Api.Domain;
using Customers.Api.Infrastructure.Security;

using Microsoft.Extensions.Options;

namespace Customers.Api.Features.Auth.Refresh;

public class RefreshHandler(
    ICustomerRepository customers,
    IRefreshTokenRepository refreshTokens,
    JwtTokenIssuer issuer,
    IRefreshTokenGenerator generator,
    IOptions<JwtOptions> jwt,
    TimeProvider time,
    ILogger<RefreshHandler> logger)
{
    public async Task<RefreshResult> HandleAsync(string? rawToken, CancellationToken ct)
    {
        // No cookie is normal for anonymous page loads: no log.
        if (string.IsNullOrEmpty(rawToken))
            return new RefreshResult.Unauthorized();

        var old = await refreshTokens.GetByHashAsync(RefreshTokenHashing.Hash(rawToken), ct);
        if (old is null)
            return Fail();

        var now = time.GetUtcNow();
        if (old.IsExpired(now))
            return Fail();

        // A revoked token presented again is a replay.
        if (old.RevokedAt is not null)
            return await Reuse(old, now, ct);

        var customer = await customers.GetByIdAsync(old.CustomerId, ct);
        if (customer is null)
            return Fail();

        var options = jwt.Value;
        var raw = generator.NewToken();
        var next = RefreshToken.Issue(customer.Id, old.FamilyId, RefreshTokenHashing.Hash(raw), time,
            TimeSpan.FromHours(options.RefreshTokenLifetimeHours));
        // Revoke + insert are atomic; losing the revoke means a concurrent request already used this token.
        if (!await refreshTokens.RotateAsync(old.Id, next, now, ct))
            return await Reuse(old, now, ct);

        logger.LogInformation("Refresh succeeded for customer {CustomerId}", customer.Id);
        return new RefreshResult.Success(issuer.Issue(customer.Id, customer.Name), options.LifetimeMinutes * 60, raw,
            next.ExpiresAt);
    }

    private async Task<RefreshResult> Reuse(RefreshToken old, DateTimeOffset now, CancellationToken ct)
    {
        await refreshTokens.RevokeFamilyAsync(old.FamilyId, now, ct);
        logger.LogWarning("Refresh token reuse detected for customer {CustomerId}, family {FamilyId} revoked",
            old.CustomerId, old.FamilyId);
        return new RefreshResult.Unauthorized();
    }

    private RefreshResult Fail()
    {
        logger.LogWarning("Refresh failed");
        return new RefreshResult.Unauthorized();
    }
}

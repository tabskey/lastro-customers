namespace Customers.Api.Domain;

public interface IRefreshTokenRepository
{
    Task AddAsync(RefreshToken token, CancellationToken ct);

    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct);

    /// <summary>Revokes the old token and stores the next one in a single transaction. Returns false (nothing stored)
    /// when the old token was already revoked, i.e. it lost a race.</summary>
    Task<bool> RotateAsync(Guid oldId, RefreshToken next, DateTimeOffset at, CancellationToken ct);

    Task RevokeFamilyAsync(Guid familyId, DateTimeOffset at, CancellationToken ct);
}

using Customers.Api.Domain;

namespace Customers.Api.Infrastructure;

public class RefreshTokenRepository(CustomersDbContext db) : IRefreshTokenRepository
{
    public async Task AddAsync(RefreshToken token, CancellationToken ct)
    {
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync(ct);
    }
}

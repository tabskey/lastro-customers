namespace Customers.Api.Domain;

public sealed class RefreshToken
{
    private RefreshToken() { }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid FamilyId { get; private set; }
    public string TokenHash { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    public static RefreshToken Issue(Guid customerId, Guid familyId, string tokenHash, TimeProvider time,
        TimeSpan lifetime)
    {
        var now = time.GetUtcNow();
        return new RefreshToken
        {
            Id = Guid.CreateVersion7(now),
            CustomerId = customerId,
            FamilyId = familyId,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now.Add(lifetime),
        };
    }
}

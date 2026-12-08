using Customers.Api.Domain;
using Customers.Api.Infrastructure.Security;

using Microsoft.Extensions.Time.Testing;

namespace Customers.UnitTests.Features.Auth;

public class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Issue_ValidArguments_SetsFields()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var familyId = Guid.NewGuid();

        // Act
        var token = RefreshToken.Issue(customerId, familyId, "hash", new FakeTimeProvider(Now), TimeSpan.FromHours(24));

        // Assert
        Assert.Equal(7, token.Id.Version);
        Assert.Equal(customerId, token.CustomerId);
        Assert.Equal(familyId, token.FamilyId);
        Assert.Equal("hash", token.TokenHash);
        Assert.Equal(Now, token.CreatedAt);
        Assert.Equal(Now.AddHours(24), token.ExpiresAt);
        Assert.Null(token.RevokedAt);
    }

    [Fact]
    public void Hash_SameToken_IsDeterministicBase64UrlAndDiffersFromInput()
    {
        // Arrange
        const string token = "some-raw-token";

        // Act
        var a = RefreshTokenHashing.Hash(token);
        var b = RefreshTokenHashing.Hash(token);

        // Assert
        Assert.Equal(a, b);
        Assert.NotEqual(token, a);
        Assert.Equal(43, a.Length); // SHA-256 in unpadded Base64Url
        Assert.Matches("^[A-Za-z0-9_-]+$", a);
    }

    [Fact]
    public void Hash_DifferentTokens_DifferentHashes()
    {
        // Arrange
        // Act
        var a = RefreshTokenHashing.Hash("token-a");
        var b = RefreshTokenHashing.Hash("token-b");

        // Assert
        Assert.NotEqual(a, b);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void IsExpired_RelativeToExpiresAt_ReturnsExpected(int secondsPastExpiry, bool expected)
    {
        // Arrange
        var token = RefreshToken.Issue(Guid.NewGuid(), Guid.NewGuid(), "hash", new FakeTimeProvider(Now),
            TimeSpan.FromHours(24));

        // Act
        var expired = token.IsExpired(token.ExpiresAt.AddSeconds(secondsPastExpiry));

        // Assert
        Assert.Equal(expected, expired);
    }
}

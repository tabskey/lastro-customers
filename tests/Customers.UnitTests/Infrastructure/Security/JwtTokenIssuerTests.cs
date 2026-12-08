using System.Security.Cryptography;

using Customers.Api.Infrastructure.Security;

using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Customers.UnitTests.Infrastructure.Security;

public class JwtTokenIssuerTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid CustomerId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static RsaSecurityKey NewKey()
    {
        var key = new RsaSecurityKey(RSA.Create(2048));
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return key;
    }

    private static RsaSecurityKey PublicOnly(RsaSecurityKey key) =>
        new(RSA.Create(key.Rsa.ExportParameters(false))) { KeyId = key.KeyId };

    private static JwtTokenIssuer NewIssuer(RsaSecurityKey key, JwtOptions? options = null) =>
        new(key, Options.Create(options ?? new JwtOptions()), new FakeTimeProvider(Now));

    private static JsonWebToken Read(string token) => new JsonWebTokenHandler().ReadJsonWebToken(token);

    private static TokenValidationParameters Parameters(SecurityKey key) => new()
    {
        IssuerSigningKey = key,
        ValidIssuer = "lastro-customers",
        ValidAudience = "lastro",
        ValidateLifetime = true,
        LifetimeValidator = (nbf, exp, _, _) => exp is not null && exp.Value.ToUniversalTime() > Now.UtcDateTime,
    };

    [Fact]
    public async Task Issue_ValidKey_TokenValidatesWithPublicKeyOnly()
    {
        // Arrange
        var key = NewKey();
        var token = NewIssuer(key).Issue(CustomerId, "Maria");

        // Act
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, Parameters(PublicOnly(key)));

        // Assert
        Assert.True(result.IsValid, result.Exception?.Message);
    }

    [Fact]
    public async Task Issue_ValidatedWithDifferentKey_Fails()
    {
        // Arrange
        var token = NewIssuer(NewKey()).Issue(CustomerId, "Maria");

        // Act
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, Parameters(NewKey()));

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Issue_ValidKey_HeaderHasRs256JwtAndKid()
    {
        // Arrange
        var key = NewKey();

        // Act
        var jwt = Read(NewIssuer(key).Issue(CustomerId, "Maria"));

        // Assert
        Assert.Equal("RS256", jwt.Alg);
        Assert.Equal("JWT", jwt.Typ);
        Assert.Equal(key.KeyId, jwt.Kid);
    }

    [Fact]
    public void Issue_ValidKey_HasSubNameIssuerAudience()
    {
        // Arrange
        var issuer = NewIssuer(NewKey());

        // Act
        var jwt = Read(issuer.Issue(CustomerId, "Maria Silva"));

        // Assert
        Assert.Equal(CustomerId.ToString(), jwt.GetClaim("sub").Value);
        Assert.Equal("Maria Silva", jwt.GetClaim("name").Value);
        Assert.Equal("lastro-customers", jwt.Issuer);
        Assert.Contains("lastro", jwt.Audiences);
    }

    [Fact]
    public void Issue_FixedClock_IatIsNowAndExpIs15MinutesLater()
    {
        // Arrange
        var issuer = NewIssuer(NewKey());

        // Act
        var jwt = Read(issuer.Issue(CustomerId, "Maria"));

        // Assert
        Assert.Equal(Now.UtcDateTime, jwt.IssuedAt);
        Assert.Equal(Now.AddMinutes(15).UtcDateTime, jwt.ValidTo);
    }

    [Fact]
    public void Issue_LifetimeMinutesIs5_ExpIs5MinutesLater()
    {
        // Arrange
        var issuer = NewIssuer(NewKey(), new JwtOptions { LifetimeMinutes = 5 });

        // Act
        var jwt = Read(issuer.Issue(CustomerId, "Maria"));

        // Assert
        Assert.Equal(Now.AddMinutes(5).UtcDateTime, jwt.ValidTo);
    }

    [Fact]
    public void Issue_CalledTwice_JtiIsPresentAndDiffers()
    {
        // Arrange
        var issuer = NewIssuer(NewKey());

        // Act
        var a = Read(issuer.Issue(CustomerId, "Maria")).Id;
        var b = Read(issuer.Issue(CustomerId, "Maria")).Id;

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(a));
        Assert.False(string.IsNullOrWhiteSpace(b));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Issue_ValidKey_HasExactlyTheExpectedClaims()
    {
        // Arrange
        var issuer = NewIssuer(NewKey());

        // Act
        var jwt = Read(issuer.Issue(CustomerId, "Maria"));

        // Assert
        var types = jwt.Claims.Select(c => c.Type).ToHashSet();
        Assert.Equal(new HashSet<string> { "sub", "name", "jti", "iss", "aud", "iat", "nbf", "exp" }, types);
    }

    [Theory]
    [InlineData("email")]
    [InlineData("cpf")]
    [InlineData("birthdate")]
    public void Issue_ValidKey_HasNoPersonalDataClaims(string claim)
    {
        // Arrange
        var issuer = NewIssuer(NewKey());

        // Act
        var jwt = Read(issuer.Issue(CustomerId, "Maria"));

        // Assert
        Assert.False(jwt.TryGetClaim(claim, out _));
    }
}

using System.Security.Claims;
using System.Security.Cryptography;

using Customers.Api.Infrastructure.Security;

using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Customers.UnitTests.Infrastructure.Security;

public class JwtValidationTests
{
    private static readonly Guid CustomerId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static RsaSecurityKey NewKey()
    {
        var key = new RsaSecurityKey(RSA.Create(2048));
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return key;
    }

    private static string Issue(RsaSecurityKey key, JwtOptions options, DateTimeOffset? now = null) =>
        new JwtTokenIssuer(key, Options.Create(options), new FakeTimeProvider(now ?? DateTimeOffset.UtcNow))
            .Issue(CustomerId, "Maria");

    private static Task<TokenValidationResult> Validate(string token, SecurityKey key, JwtOptions? options = null) =>
        new JsonWebTokenHandler().ValidateTokenAsync(token, JwtValidation.Parameters(options ?? new JwtOptions(), key));

    private static string Create(SecurityTokenDescriptor d)
    {
        d.Issuer = "lastro-customers";
        d.Audience = "lastro";
        d.Expires = DateTime.UtcNow.AddMinutes(15);
        d.Subject = new ClaimsIdentity([new Claim("sub", CustomerId.ToString())]);
        return new JsonWebTokenHandler().CreateToken(d);
    }

    [Fact]
    public async Task Parameters_ValidToken_IsValid()
    {
        // Arrange
        var key = NewKey();
        var token = Issue(key, new JwtOptions());

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.True(result.IsValid, result.Exception?.Message);
    }

    [Fact]
    public void Parameters_Default_PinsAlgorithmTypeAndSkew()
    {
        // Arrange
        var options = new JwtOptions();

        // Act
        var p = JwtValidation.Parameters(options, NewKey());

        // Assert
        Assert.Equal([SecurityAlgorithms.RsaSha256], p.ValidAlgorithms);
        Assert.Equal(["JWT"], p.ValidTypes);
        Assert.Equal(TimeSpan.FromSeconds(30), p.ClockSkew);
    }

    [Fact]
    public async Task Parameters_DifferentSigningKey_IsInvalid()
    {
        // Arrange
        var token = Issue(NewKey(), new JwtOptions());

        // Act
        var result = await Validate(token, NewKey());

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Parameters_WrongIssuer_IsInvalid()
    {
        // Arrange
        var key = NewKey();
        var token = Issue(key, new JwtOptions { Issuer = "someone-else" });

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Parameters_WrongAudience_IsInvalid()
    {
        // Arrange
        var key = NewKey();
        var token = Issue(key, new JwtOptions { Audience = "other-aud" });

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Parameters_ExpiredWithinSkew_IsValid()
    {
        // Arrange
        var key = NewKey();
        var issuedAt = DateTimeOffset.UtcNow.AddMinutes(-15).AddSeconds(-10);
        var token = Issue(key, new JwtOptions { LifetimeMinutes = 15 }, issuedAt);

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.True(result.IsValid, result.Exception?.Message);
    }

    [Fact]
    public async Task Parameters_ExpiredBeyondSkew_IsInvalid()
    {
        // Arrange
        var key = NewKey();
        var issuedAt = DateTimeOffset.UtcNow.AddMinutes(-15).AddSeconds(-60);
        var token = Issue(key, new JwtOptions { LifetimeMinutes = 15 }, issuedAt);

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Parameters_Hs256Token_IsInvalid()
    {
        // Arrange
        var hmac = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)) { KeyId = "hmac" };
        var token = Create(new SecurityTokenDescriptor
        {
            TokenType = "JWT",
            SigningCredentials = new SigningCredentials(hmac, SecurityAlgorithms.HmacSha256),
        });

        // Act
        var result = await Validate(token, hmac);

        // Assert
        Assert.False(result.IsValid);
        // The library folds the algorithm rejection into a signature failure.
        Assert.IsType<SecurityTokenInvalidSignatureException>(result.Exception);
        var unpinned = JwtValidation.Parameters(new JwtOptions(), hmac);
        unpinned.ValidAlgorithms = null;
        Assert.True((await new JsonWebTokenHandler().ValidateTokenAsync(token, unpinned)).IsValid);
    }

    [Fact]
    public async Task Parameters_AtJwtType_IsInvalid()
    {
        // Arrange
        var key = NewKey();
        var token = Create(new SecurityTokenDescriptor
        {
            TokenType = "at+jwt",
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
        });

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Parameters_UnsignedToken_IsInvalid()
    {
        // Arrange
        var key = NewKey();
        var token = Create(new SecurityTokenDescriptor { TokenType = "JWT" });

        // Act
        var result = await Validate(token, key);

        // Assert
        Assert.False(result.IsValid);
    }
}

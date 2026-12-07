using System.Security.Cryptography;

using Customers.Api.Infrastructure.Security;

using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Customers.UnitTests.Infrastructure.Security;

public class RsaKeyLoaderTests : IDisposable
{
    private readonly List<string> _files = [];

    public void Dispose()
    {
        foreach (var f in _files)
        {
            File.Delete(f);
        }
    }

    private string TempFile(string content)
    {
        var path = Path.GetTempFileName();
        _files.Add(path);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public async Task LoadPrivate_ValidPem_ReturnsKeyThatSignsValidTokens()
    {
        // Arrange
        using var rsa = RSA.Create(2048);
        var path = TempFile(rsa.ExportPkcs8PrivateKeyPem());

        // Act
        var key = RsaKeyLoader.LoadPrivate(path);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new System.Security.Claims.ClaimsIdentity([new("sub", "x")]),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
        });
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            IssuerSigningKey = new RsaSecurityKey(rsa.ExportParameters(false)),
            ValidateIssuer = false,
            ValidateAudience = false,
        });

        // Assert
        Assert.True(result.IsValid, result.Exception?.Message);
    }

    [Fact]
    public void LoadPrivate_ValidPem_KeyIdIsBase64UrlJwkThumbprint()
    {
        // Arrange
        using var rsa = RSA.Create(2048);
        var path = TempFile(rsa.ExportRSAPrivateKeyPem());

        // Act
        var key = RsaKeyLoader.LoadPrivate(path);

        // Assert
        Assert.Equal(Base64UrlEncoder.Encode(key.ComputeJwkThumbprint()), key.KeyId);
        Assert.Equal(
            Base64UrlEncoder.Encode(new RsaSecurityKey(rsa.ExportParameters(false)).ComputeJwkThumbprint()),
            key.KeyId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void LoadPrivate_MissingOrEmptyPath_ThrowsNamingSetting(string? path)
    {
        // Arrange

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => RsaKeyLoader.LoadPrivate(path));

        // Assert
        Assert.Contains("Jwt:PrivateKeyPath", ex.Message);
    }

    [Fact]
    public void LoadPrivate_FileDoesNotExist_ThrowsNamingSetting()
    {
        // Arrange
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".pem");

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => RsaKeyLoader.LoadPrivate(path));

        // Assert
        Assert.Contains("Jwt:PrivateKeyPath", ex.Message);
    }

    [Fact]
    public void LoadPrivate_InvalidKeyContent_ThrowsWithoutLeakingContent()
    {
        // Arrange
        const string secret = "TOP-SECRET-GARBAGE-12345";
        var path = TempFile($"-----BEGIN PRIVATE KEY-----\n{secret}\n-----END PRIVATE KEY-----\n");

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => RsaKeyLoader.LoadPrivate(path));

        // Assert
        Assert.DoesNotContain(secret, ex.Message);
        Assert.DoesNotContain("BEGIN", ex.Message);
    }

    [Fact]
    public void LoadPrivate_PublicKeyOnlyPem_ThrowsWithoutLeakingContent()
    {
        // Arrange
        using var rsa = RSA.Create(2048);
        var pem = rsa.ExportSubjectPublicKeyInfoPem();
        var path = TempFile(pem);

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => RsaKeyLoader.LoadPrivate(path));

        // Assert
        Assert.DoesNotContain("BEGIN", ex.Message);
        Assert.DoesNotContain(pem.Split('\n')[1], ex.Message);
    }

    [Fact]
    public void LoadPrivate_KeySmallerThan2048Bits_Throws()
    {
        // Arrange
        using var rsa = RSA.Create(1024);
        var pem = rsa.ExportPkcs8PrivateKeyPem();
        var path = TempFile(pem);

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => RsaKeyLoader.LoadPrivate(path));

        // Assert
        Assert.Contains("Jwt:PrivateKeyPath", ex.Message);
        Assert.Contains("2048", ex.Message);
        Assert.DoesNotContain("BEGIN", ex.Message);
        Assert.DoesNotContain(pem.Split('\n')[1], ex.Message);
    }
}

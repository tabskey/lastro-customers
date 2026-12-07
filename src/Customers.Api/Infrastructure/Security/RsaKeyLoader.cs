using System.Security.Cryptography;

using Microsoft.IdentityModel.Tokens;

namespace Customers.Api.Infrastructure.Security;

public static class RsaKeyLoader
{
    // The RSA is not disposed on purpose: the key lives as long as the app (singleton).
    public static RsaSecurityKey LoadPrivate(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("Jwt:PrivateKeyPath is not configured");
        }

        if (!File.Exists(path))
        {
            throw new InvalidOperationException("Jwt:PrivateKeyPath does not point to an existing file");
        }

        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(File.ReadAllText(path));
            // Throws CryptographicException for a public-only PEM, which imports fine but cannot sign.
            _ = rsa.ExportParameters(true);
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            rsa.Dispose();
            // Not chained: the inner message could echo key material.
            throw new InvalidOperationException("Jwt:PrivateKeyPath file is not a valid PEM private key");
        }

        if (rsa.KeySize < 2048)
        {
            rsa.Dispose();
            throw new InvalidOperationException("Jwt:PrivateKeyPath key must be at least 2048 bits.");
        }

        var key = new RsaSecurityKey(rsa);
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return key;
    }
}

using System.Security.Cryptography;

using Microsoft.AspNetCore.WebUtilities;

namespace Customers.Api.Infrastructure.Security;

public interface IRefreshTokenGenerator
{
    string NewToken();
}

public class CryptoRefreshTokenGenerator : IRefreshTokenGenerator
{
    public string NewToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
}

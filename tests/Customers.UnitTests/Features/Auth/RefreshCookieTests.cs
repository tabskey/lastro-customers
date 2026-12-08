using Customers.Api.Features.Auth;

using Microsoft.AspNetCore.Http;

namespace Customers.UnitTests.Features.Auth;

public class RefreshCookieTests
{
    private static readonly DateTimeOffset Expires = new(2026, 6, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Options_Expires_HasSecureFlagsPathAndExpiry()
    {
        // Arrange
        // Act
        var options = RefreshCookie.Options(Expires);

        // Assert
        Assert.True(options.HttpOnly);
        Assert.True(options.Secure);
        Assert.Equal(SameSiteMode.Strict, options.SameSite);
        Assert.Equal("/api/v1/auth", options.Path);
        Assert.Equal(Expires, options.Expires);
    }

    [Fact]
    public void Append_Token_SetsHardenedSetCookieHeader()
    {
        // Arrange
        var http = new DefaultHttpContext();

        // Act
        RefreshCookie.Append(http.Response, "the-token", Expires);

        // Assert
        var header = http.Response.Headers.SetCookie.ToString().ToLowerInvariant();
        Assert.Contains("lastro_refresh=the-token", header);
        Assert.Contains("httponly", header);
        Assert.Contains("secure", header);
        Assert.Contains("samesite=strict", header);
        Assert.Contains("path=/api/v1/auth", header);
    }

    [Fact]
    public void Delete_Response_ExpiresCookieInThePastOnSamePath()
    {
        // Arrange
        var http = new DefaultHttpContext();

        // Act
        RefreshCookie.Delete(http.Response);

        // Assert
        var header = http.Response.Headers.SetCookie.ToString().ToLowerInvariant();
        Assert.Contains("lastro_refresh=;", header);
        Assert.Contains("path=/api/v1/auth", header);
        var expires = Assert.Single(header.Split(';'), p => p.Trim().StartsWith("expires="));
        Assert.True(DateTimeOffset.Parse(expires.Trim()["expires=".Length..]) < DateTimeOffset.UtcNow);
    }
}

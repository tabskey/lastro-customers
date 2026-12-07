using System.Net;

using Customers.Api.Infrastructure.RateLimiting;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Customers.UnitTests.Infrastructure.RateLimiting;

public class ForwardedHeadersSetupTests
{
    private static async Task<IPAddress?> RunMiddleware(string[] networks, string remote, string forwardedFor)
    {
        var options = new ForwardedHeadersOptions();
        ForwardedHeadersSetup.Configure(options, networks);
        var middleware = new ForwardedHeadersMiddleware(_ => Task.CompletedTask, NullLoggerFactory.Instance, Options.Create(options));
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        context.Request.Headers["X-Forwarded-For"] = forwardedFor;

        await middleware.Invoke(context);

        return context.Connection.RemoteIpAddress;
    }

    [Fact]
    public async Task Configure_NoNetworks_IgnoresForwardedHeader()
    {
        // Arrange
        // Act
        var ip = await RunMiddleware([], "10.0.0.5", "9.9.9.9");

        // Assert
        Assert.Equal(IPAddress.Parse("10.0.0.5"), ip);
    }

    [Fact]
    public async Task Configure_RemoteInsideTrustedNetwork_HonoursForwardedHeader()
    {
        // Arrange
        // Act
        var ip = await RunMiddleware(["10.0.0.0/8"], "10.0.0.5", "9.9.9.9");

        // Assert
        Assert.Equal(IPAddress.Parse("9.9.9.9"), ip);
    }

    [Fact]
    public async Task Configure_RemoteOutsideTrustedNetwork_IgnoresForwardedHeader()
    {
        // Arrange
        // Act
        var ip = await RunMiddleware(["10.0.0.0/8"], "192.168.1.7", "9.9.9.9");

        // Assert
        Assert.Equal(IPAddress.Parse("192.168.1.7"), ip);
    }

    [Fact]
    public async Task Configure_IPv6LoopbackNetwork_HonoursForwardedHeader()
    {
        // Arrange
        // Act
        var ip = await RunMiddleware(["::1/128"], "::1", "9.9.9.9");

        // Assert
        Assert.Equal(IPAddress.Parse("9.9.9.9"), ip);
    }

    [Theory]
    [InlineData("not-a-cidr")]
    [InlineData("10.0.0.5/8")]
    public void Configure_InvalidCidr_ThrowsWithSettingName(string cidr)
    {
        // Arrange
        var options = new ForwardedHeadersOptions();

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => ForwardedHeadersSetup.Configure(options, [cidr]));

        // Assert
        Assert.Contains("ForwardedHeaders:KnownNetworks", ex.Message);
        Assert.Contains(cidr, ex.Message);
    }
}

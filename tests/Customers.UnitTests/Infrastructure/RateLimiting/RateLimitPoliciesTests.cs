using System.Net;
using System.Text.Json;
using System.Threading.RateLimiting;

using Customers.Api.Infrastructure.RateLimiting;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace Customers.UnitTests.Infrastructure.RateLimiting;

public class RateLimitPoliciesTests
{
    private static DefaultHttpContext ContextWithIp(string? ip)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = ip is null ? null : IPAddress.Parse(ip);
        return context;
    }

    private static RegisterRateLimitOptions Options(int permit = 3) =>
        new() { PermitLimit = permit, WindowSeconds = 60, SegmentsPerWindow = 6 };

    [Fact]
    public void RegisterRateLimitOptions_New_HasDefaults()
    {
        // Arrange
        // Act
        var options = new RegisterRateLimitOptions();

        // Assert
        Assert.Equal(10, options.PermitLimit);
        Assert.Equal(60, options.WindowSeconds);
        Assert.Equal(6, options.SegmentsPerWindow);
    }

    [Fact]
    public void RegisterPartition_SameIp_SameKey()
    {
        // Arrange
        var a = ContextWithIp("10.0.0.1");
        var b = ContextWithIp("10.0.0.1");

        // Act
        var keyA = RateLimitPolicies.RegisterPartition(a, Options()).PartitionKey;
        var keyB = RateLimitPolicies.RegisterPartition(b, Options()).PartitionKey;

        // Assert
        Assert.Equal(keyA, keyB);
    }

    [Fact]
    public void RegisterPartition_DifferentIps_DifferentKeys()
    {
        // Arrange
        var a = ContextWithIp("10.0.0.1");
        var b = ContextWithIp("10.0.0.2");

        // Act
        var keyA = RateLimitPolicies.RegisterPartition(a, Options()).PartitionKey;
        var keyB = RateLimitPolicies.RegisterPartition(b, Options()).PartitionKey;

        // Assert
        Assert.NotEqual(keyA, keyB);
    }

    [Fact]
    public void RegisterPartition_NullIp_UsesUnknownKey()
    {
        // Arrange
        var context = ContextWithIp(null);

        // Act
        var partition = RateLimitPolicies.RegisterPartition(context, Options());

        // Assert
        Assert.Equal("unknown", partition.PartitionKey);
    }

    [Fact]
    public void RegisterPartition_OverPermitLimit_RejectsFourth()
    {
        // Arrange
        var partition = RateLimitPolicies.RegisterPartition(ContextWithIp("10.0.0.1"), Options(permit: 3));
        using var limiter = partition.Factory(partition.PartitionKey);

        // Act
        var leases = Enumerable.Range(0, 4).Select(_ => limiter.AttemptAcquire()).ToList();

        // Assert
        Assert.All(leases.Take(3), l => Assert.True(l.IsAcquired));
        Assert.False(leases[3].IsAcquired);
    }

    [Fact]
    public void RegisterPartition_Factory_CreatesSlidingWindowLimiter()
    {
        // Arrange
        var partition = RateLimitPolicies.RegisterPartition(ContextWithIp("10.0.0.1"), Options());

        // Act
        using var limiter = partition.Factory(partition.PartitionKey);

        // Assert
        Assert.IsType<SlidingWindowRateLimiter>(limiter);
    }

    [Fact]
    public void LoginRateLimitOptions_New_HasDefaults()
    {
        // Arrange
        // Act
        var options = new LoginRateLimitOptions();

        // Assert
        Assert.Equal(5, options.PermitLimit);
        Assert.Equal(60, options.WindowSeconds);
        Assert.Equal(6, options.SegmentsPerWindow);
    }

    [Fact]
    public void LoginPolicyName_IsLogin()
    {
        // Arrange
        // Act
        // Assert
        Assert.Equal("login", RateLimitPolicies.Login);
    }

    [Fact]
    public void LoginPartition_OverPermitLimit_RejectsSixth()
    {
        // Arrange
        var partition = RateLimitPolicies.LoginPartition(ContextWithIp("10.0.0.1"), new LoginRateLimitOptions());
        using var limiter = partition.Factory(partition.PartitionKey);

        // Act
        var leases = Enumerable.Range(0, 6).Select(_ => limiter.AttemptAcquire()).ToList();

        // Assert
        Assert.IsType<SlidingWindowRateLimiter>(limiter);
        Assert.All(leases.Take(5), l => Assert.True(l.IsAcquired));
        Assert.False(leases[5].IsAcquired);
    }

    [Fact]
    public void LoginPartition_DifferentIps_DifferentKeys()
    {
        // Arrange
        var options = new LoginRateLimitOptions();

        // Act
        var a = RateLimitPolicies.LoginPartition(ContextWithIp("10.0.0.1"), options).PartitionKey;
        var b = RateLimitPolicies.LoginPartition(ContextWithIp("10.0.0.2"), options).PartitionKey;

        // Assert
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void RefreshRateLimitOptions_New_HasDefaults()
    {
        // Arrange
        // Act
        var options = new RefreshRateLimitOptions();

        // Assert
        Assert.Equal(10, options.PermitLimit);
        Assert.Equal(60, options.WindowSeconds);
        Assert.Equal(6, options.SegmentsPerWindow);
    }

    [Fact]
    public void RefreshPolicyName_IsRefresh()
    {
        // Arrange
        // Act
        // Assert
        Assert.Equal("refresh", RateLimitPolicies.Refresh);
    }

    [Fact]
    public void RefreshPartition_OverPermitLimit_RejectsEleventh()
    {
        // Arrange
        var partition = RateLimitPolicies.RefreshPartition(ContextWithIp("10.0.0.1"), new RefreshRateLimitOptions());
        using var limiter = partition.Factory(partition.PartitionKey);

        // Act
        var leases = Enumerable.Range(0, 11).Select(_ => limiter.AttemptAcquire()).ToList();

        // Assert
        Assert.IsType<SlidingWindowRateLimiter>(limiter);
        Assert.All(leases.Take(10), l => Assert.True(l.IsAcquired));
        Assert.False(leases[10].IsAcquired);
    }

    [Fact]
    public void RefreshPartition_DifferentIps_DifferentKeys()
    {
        // Arrange
        var options = new RefreshRateLimitOptions();

        // Act
        var a = RateLimitPolicies.RefreshPartition(ContextWithIp("10.0.0.1"), options).PartitionKey;
        var b = RateLimitPolicies.RefreshPartition(ContextWithIp("10.0.0.2"), options).PartitionKey;

        // Assert
        Assert.NotEqual(a, b);
    }

    private static async Task<(DefaultHttpContext Http, int Status)> RunOnRejected(RateLimitLease lease, int fallback)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider(),
        };
        http.Response.Body = new MemoryStream();
        var context = new OnRejectedContext { HttpContext = http, Lease = lease };

        await RateLimitPolicies.OnRejected(fallback)(context, CancellationToken.None);

        return (http, http.Response.StatusCode);
    }

    [Fact]
    public async Task OnRejected_NoRetryAfterMetadata_UsesFallbackAndWrites429ProblemDetails()
    {
        // Arrange
        using var limiter = new SlidingWindowRateLimiter(new SlidingWindowRateLimiterOptions
        {
            PermitLimit = 1,
            Window = TimeSpan.FromSeconds(60),
            SegmentsPerWindow = 6,
            QueueLimit = 0,
        });
        limiter.AttemptAcquire();
        using var rejected = limiter.AttemptAcquire();

        // Act
        var (http, status) = await RunOnRejected(rejected, 60);

        // Assert
        Assert.Equal(StatusCodes.Status429TooManyRequests, status);
        Assert.Equal("60", http.Response.Headers.RetryAfter.ToString());
        Assert.StartsWith("application/problem+json", http.Response.ContentType);
        http.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(http.Response.Body);
        Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("type").GetString()));
        Assert.Equal(429, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("Muitas requisições. Tente novamente mais tarde.", json.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task OnRejected_WithRetryAfterMetadata_UsesMetadataInsteadOfFallback()
    {
        // Arrange
        using var limiter = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
        {
            PermitLimit = 1,
            Window = TimeSpan.FromSeconds(30),
            QueueLimit = 0,
        });
        limiter.AttemptAcquire();
        using var rejected = limiter.AttemptAcquire();

        // Act
        var (http, status) = await RunOnRejected(rejected, 999);

        // Assert
        Assert.Equal(StatusCodes.Status429TooManyRequests, status);
        Assert.True(int.TryParse(http.Response.Headers.RetryAfter.ToString(), out var seconds));
        Assert.InRange(seconds, 1, 30);
        Assert.NotEqual(999, seconds);
    }
}

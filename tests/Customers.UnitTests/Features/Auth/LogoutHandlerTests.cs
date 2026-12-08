using Customers.Api.Domain;
using Customers.Api.Features.Auth.Logout;
using Customers.Api.Infrastructure.Security;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Customers.UnitTests.Features.Auth;

public class LogoutHandlerTests
{
    private const string Raw = "raw-refresh-token";

    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly IRefreshTokenRepository _refreshTokens = Substitute.For<IRefreshTokenRepository>();
    private readonly FakeTimeProvider _time = new(Now);
    private readonly ILogger<LogoutHandler> _logger = Substitute.For<ILogger<LogoutHandler>>();

    private LogoutHandler Sut() => new(_refreshTokens, _time, _logger);

    private RefreshToken StoreToken(TimeSpan? lifetime = null, bool revoked = false)
    {
        var token = RefreshToken.Issue(Guid.NewGuid(), Guid.CreateVersion7(), RefreshTokenHashing.Hash(Raw), _time,
            lifetime ?? TimeSpan.FromHours(24));
        if (revoked)
            typeof(RefreshToken).GetProperty(nameof(RefreshToken.RevokedAt))!.SetValue(token, Now.AddMinutes(-1));
        _refreshTokens.GetByHashAsync(RefreshTokenHashing.Hash(Raw), Arg.Any<CancellationToken>()).Returns(token);
        return token;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task HandleAsync_NullOrEmptyToken_DoesNotTouchRepository(string? raw)
    {
        // Arrange
        // Act
        await Sut().HandleAsync(raw, CancellationToken.None);

        // Assert
        await _refreshTokens.DidNotReceiveWithAnyArgs().GetByHashAsync(default!, default);
        await _refreshTokens.DidNotReceiveWithAnyArgs().RevokeFamilyAsync(default, default, default);
    }

    [Fact]
    public async Task HandleAsync_UnknownToken_DoesNotRevokeAndDoesNotThrow()
    {
        // Arrange
        _refreshTokens.GetByHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((RefreshToken?)null);

        // Act
        var exception = await Record.ExceptionAsync(() => Sut().HandleAsync(Raw, CancellationToken.None));

        // Assert
        Assert.Null(exception);
        await _refreshTokens.DidNotReceiveWithAnyArgs().RevokeFamilyAsync(default, default, default);
    }

    [Fact]
    public async Task HandleAsync_ActiveToken_RevokesFamilyOnceAtCurrentTime()
    {
        // Arrange
        var token = StoreToken();
        using var cts = new CancellationTokenSource();

        // Act
        await Sut().HandleAsync(Raw, cts.Token);

        // Assert
        await _refreshTokens.Received(1).RevokeFamilyAsync(token.FamilyId, Now, cts.Token);
        await _refreshTokens.ReceivedWithAnyArgs(1).RevokeFamilyAsync(default, default, default);
    }

    [Fact]
    public async Task HandleAsync_AnyToken_LooksUpByHashNeverByRawToken()
    {
        // Arrange
        StoreToken();

        // Act
        await Sut().HandleAsync(Raw, CancellationToken.None);

        // Assert
        await _refreshTokens.Received(1).GetByHashAsync(RefreshTokenHashing.Hash(Raw), Arg.Any<CancellationToken>());
        await _refreshTokens.DidNotReceive().GetByHashAsync(Raw, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_AlreadyRevokedToken_StillRevokesWholeFamily()
    {
        // Arrange
        var token = StoreToken(revoked: true);

        // Act
        await Sut().HandleAsync(Raw, CancellationToken.None);

        // Assert
        await _refreshTokens.Received(1).RevokeFamilyAsync(token.FamilyId, Now, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_ExpiredToken_StillRevokesFamily()
    {
        // Arrange
        var token = StoreToken(TimeSpan.FromHours(24));
        _time.Advance(TimeSpan.FromHours(25));

        // Act
        await Sut().HandleAsync(Raw, CancellationToken.None);

        // Assert
        await _refreshTokens.Received(1).RevokeFamilyAsync(token.FamilyId, Now.AddHours(25), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("active")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task HandleAsync_AnyOutcome_NeverLogsRawTokenOrHash(string scenario)
    {
        // Arrange
        if (scenario == "active") StoreToken();
        if (scenario == "revoked") StoreToken(revoked: true);
        if (scenario == "unknown")
            _refreshTokens.GetByHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((RefreshToken?)null);

        // Act
        await Sut().HandleAsync(Raw, CancellationToken.None);

        // Assert
        var rendered = _logger.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(c => c.GetArguments()[2]!.ToString()!)
            .ToList();
        Assert.All(rendered, text =>
        {
            Assert.DoesNotContain(Raw, text);
            Assert.DoesNotContain(RefreshTokenHashing.Hash(Raw), text);
        });
    }
}

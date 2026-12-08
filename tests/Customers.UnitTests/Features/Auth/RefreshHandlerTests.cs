using System.Security.Cryptography;

using Customers.Api.Domain;
using Customers.Api.Features.Auth.Refresh;
using Customers.Api.Infrastructure.Security;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

namespace Customers.UnitTests.Features.Auth;

public class RefreshHandlerTests
{
    private const string OldRaw = "old-raw-refresh-token";
    private const string NewRaw = "new-raw-refresh-token";

    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly ICustomerRepository _customers = Substitute.For<ICustomerRepository>();
    private readonly IRefreshTokenRepository _refreshTokens = Substitute.For<IRefreshTokenRepository>();
    private readonly IRefreshTokenGenerator _generator = Substitute.For<IRefreshTokenGenerator>();
    private readonly FakeTimeProvider _time = new(Now);
    private readonly JwtOptions _jwt = new();
    private readonly ILogger<RefreshHandler> _logger = Substitute.For<ILogger<RefreshHandler>>();

    public RefreshHandlerTests()
    {
        _generator.NewToken().Returns(NewRaw);
        _refreshTokens.RotateAsync(Arg.Any<Guid>(), Arg.Any<RefreshToken>(), Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).Returns(true);
    }

    private RefreshHandler Sut()
    {
        var key = new RsaSecurityKey(RSA.Create(2048));
        var issuer = new JwtTokenIssuer(key, Options.Create(_jwt), _time);
        return new RefreshHandler(_customers, _refreshTokens, issuer, _generator, Options.Create(_jwt), _time, _logger);
    }

    private Customer StoreCustomer()
    {
        Cpf.TryCreate("529.982.247-25", out var cpf);
        var customer = Customer.Create("Maria Silva", cpf!, "maria@example.com", new DateOnly(1990, 1, 1), 1000m,
            "hash", _time).Value!;
        _customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        return customer;
    }

    private RefreshToken StoreToken(Guid customerId, TimeSpan? lifetime = null, bool revoked = false)
    {
        var token = RefreshToken.Issue(customerId, Guid.CreateVersion7(), RefreshTokenHashing.Hash(OldRaw), _time,
            lifetime ?? TimeSpan.FromHours(24));
        if (revoked)
            typeof(RefreshToken).GetProperty(nameof(RefreshToken.RevokedAt))!.SetValue(token, Now.AddMinutes(-1));
        _refreshTokens.GetByHashAsync(RefreshTokenHashing.Hash(OldRaw), Arg.Any<CancellationToken>()).Returns(token);
        return token;
    }

    [Fact]
    public async Task HandleAsync_ValidToken_ReturnsNewPairForCustomer()
    {
        // Arrange
        var customer = StoreCustomer();
        StoreToken(customer.Id);

        // Act
        var result = await Sut().HandleAsync(OldRaw, CancellationToken.None);

        // Assert
        var success = Assert.IsType<RefreshResult.Success>(result);
        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(success.AccessToken);
        Assert.Equal(customer.Id.ToString(), jwt.Subject);
        Assert.Equal(customer.Name, jwt.GetClaim("name").Value);
        Assert.Equal(900, success.ExpiresInSeconds);
        Assert.Equal(NewRaw, success.RefreshToken);
        Assert.NotEqual(OldRaw, success.RefreshToken);
        Assert.Equal(Now.AddHours(24), success.RefreshExpiresAt);
    }

    [Fact]
    public async Task HandleAsync_ValidToken_RotatesWithSameFamilyAndStoresOnlyNewHash()
    {
        // Arrange
        var customer = StoreCustomer();
        var old = StoreToken(customer.Id);
        RefreshToken? saved = null;
        await _refreshTokens.RotateAsync(Arg.Any<Guid>(), Arg.Do<RefreshToken>(t => saved = t), Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>());

        // Act
        await Sut().HandleAsync(OldRaw, CancellationToken.None);

        // Assert
        Assert.NotNull(saved);
        Assert.Equal(old.FamilyId, saved.FamilyId);
        Assert.Equal(customer.Id, saved.CustomerId);
        Assert.Equal(RefreshTokenHashing.Hash(NewRaw), saved.TokenHash);
        Assert.NotEqual(old.TokenHash, saved.TokenHash);
        Assert.NotEqual(NewRaw, saved.TokenHash);
        Assert.Equal(Now.AddHours(24), saved.ExpiresAt);
        await _refreshTokens.Received(1).RotateAsync(old.Id, saved, Now, Arg.Any<CancellationToken>());
        await _refreshTokens.DidNotReceiveWithAnyArgs().RevokeFamilyAsync(default, default, default);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task HandleAsync_NullOrEmptyToken_ReturnsUnauthorizedWithoutTouchingRepositories(string? raw)
    {
        // Arrange
        // Act
        var result = await Sut().HandleAsync(raw, CancellationToken.None);

        // Assert
        Assert.IsType<RefreshResult.Unauthorized>(result);
        await _refreshTokens.DidNotReceiveWithAnyArgs().GetByHashAsync(default!, default);
        await _refreshTokens.DidNotReceiveWithAnyArgs().RotateAsync(default, default!, default, default);
        await _customers.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
        Assert.DoesNotContain(_logger.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(ILogger.Log));
    }

    [Fact]
    public async Task HandleAsync_UnknownToken_ReturnsUnauthorizedAndSavesNothing()
    {
        // Arrange
        _refreshTokens.GetByHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((RefreshToken?)null);

        // Act
        var result = await Sut().HandleAsync(OldRaw, CancellationToken.None);

        // Assert
        Assert.IsType<RefreshResult.Unauthorized>(result);
        await _refreshTokens.DidNotReceiveWithAnyArgs().RotateAsync(default, default!, default, default);
        await _refreshTokens.DidNotReceiveWithAnyArgs().RevokeFamilyAsync(default, default, default);
    }

    [Fact]
    public async Task HandleAsync_LooksUpByHashNeverByRawToken()
    {
        // Arrange
        _refreshTokens.GetByHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((RefreshToken?)null);

        // Act
        await Sut().HandleAsync(OldRaw, CancellationToken.None);

        // Assert
        await _refreshTokens.Received(1).GetByHashAsync(RefreshTokenHashing.Hash(OldRaw), Arg.Any<CancellationToken>());
        await _refreshTokens.DidNotReceive().GetByHashAsync(OldRaw, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(-1)] // expired a second ago
    [InlineData(0)] // exactly at ExpiresAt
    public async Task HandleAsync_ExpiredToken_ReturnsUnauthorizedWithoutRevokingFamily(int secondsFromNow)
    {
        // Arrange
        var customer = StoreCustomer();
        StoreToken(customer.Id, TimeSpan.FromHours(24));
        _time.Advance(TimeSpan.FromHours(24).Add(TimeSpan.FromSeconds(-secondsFromNow)));

        // Act
        var result = await Sut().HandleAsync(OldRaw, CancellationToken.None);

        // Assert
        Assert.IsType<RefreshResult.Unauthorized>(result);
        await _refreshTokens.DidNotReceiveWithAnyArgs().RevokeFamilyAsync(default, default, default);
        await _refreshTokens.DidNotReceiveWithAnyArgs().RotateAsync(default, default!, default, default);
    }

    [Fact]
    public async Task HandleAsync_AlreadyRevokedToken_RevokesFamilyAndReturnsUnauthorized()
    {
        // Arrange
        var customer = StoreCustomer();
        var old = StoreToken(customer.Id, revoked: true);

        // Act
        var result = await Sut().HandleAsync(OldRaw, CancellationToken.None);

        // Assert
        Assert.IsType<RefreshResult.Unauthorized>(result);
        await _refreshTokens.Received(1).RevokeFamilyAsync(old.FamilyId, Now, Arg.Any<CancellationToken>());
        await _refreshTokens.DidNotReceiveWithAnyArgs().RotateAsync(default, default!, default, default);
    }

    [Fact]
    public async Task HandleAsync_AlreadyRevokedToken_LogsWarningWithCustomerAndFamilyOnly()
    {
        // Arrange
        var customer = StoreCustomer();
        var old = StoreToken(customer.Id, revoked: true);

        // Act
        await Sut().HandleAsync(OldRaw, CancellationToken.None);

        // Assert
        var warnings = _logger.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log))
            .Where(c => (LogLevel)c.GetArguments()[0]! == LogLevel.Warning)
            .Select(c => c.GetArguments()[2]!.ToString()!)
            .ToList();
        var warning = Assert.Single(warnings);
        Assert.Contains(customer.Id.ToString(), warning);
        Assert.Contains(old.FamilyId.ToString(), warning);
        Assert.DoesNotContain(customer.Email, warning);
        Assert.DoesNotContain(customer.Name, warning);
    }

    [Fact]
    public async Task HandleAsync_LostRevokeRace_TreatedAsReuseAndRevokesFamily()
    {
        // Arrange
        var customer = StoreCustomer();
        var old = StoreToken(customer.Id);
        _refreshTokens.RotateAsync(old.Id, Arg.Any<RefreshToken>(), Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).Returns(false);

        // Act
        var result = await Sut().HandleAsync(OldRaw, CancellationToken.None);

        // Assert
        Assert.IsType<RefreshResult.Unauthorized>(result);
        await _refreshTokens.Received(1).RevokeFamilyAsync(old.FamilyId, Now, Arg.Any<CancellationToken>());
        await _refreshTokens.Received(1).RotateAsync(old.Id, Arg.Any<RefreshToken>(), Now, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_CustomerNotFound_ReturnsUnauthorizedAndSavesNothing()
    {
        // Arrange
        StoreToken(Guid.NewGuid());
        _customers.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Customer?)null);

        // Act
        var result = await Sut().HandleAsync(OldRaw, CancellationToken.None);

        // Assert
        Assert.IsType<RefreshResult.Unauthorized>(result);
        await _refreshTokens.DidNotReceiveWithAnyArgs().RotateAsync(default, default!, default, default);
    }

    [Theory]
    [InlineData("valid")]
    [InlineData("reuse")]
    [InlineData("unknown")]
    public async Task HandleAsync_AnyOutcome_NeverLogsRawToken(string scenario)
    {
        // Arrange
        var customer = StoreCustomer();
        if (scenario == "valid") StoreToken(customer.Id);
        if (scenario == "reuse") StoreToken(customer.Id, revoked: true);
        if (scenario == "unknown")
            _refreshTokens.GetByHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((RefreshToken?)null);

        // Act
        await Sut().HandleAsync(OldRaw, CancellationToken.None);

        // Assert
        var rendered = _logger.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(c => c.GetArguments()[2]!.ToString()!)
            .ToList();
        Assert.NotEmpty(rendered);
        Assert.All(rendered, text =>
        {
            Assert.DoesNotContain(OldRaw, text);
            Assert.DoesNotContain(NewRaw, text);
            Assert.DoesNotContain(RefreshTokenHashing.Hash(OldRaw), text);
        });
    }
}

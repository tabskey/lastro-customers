using System.Security.Cryptography;

using Customers.Api.Domain;
using Customers.Api.Features.Auth.Login;
using Customers.Api.Infrastructure.Security;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

namespace Customers.UnitTests.Features.Auth;

public class LoginHandlerTests
{
    private const string Password = "the-password-is-long-enough";
    private const string RawToken = "raw-refresh-token";

    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly ICustomerRepository _customers = Substitute.For<ICustomerRepository>();
    private readonly IRefreshTokenRepository _refreshTokens = Substitute.For<IRefreshTokenRepository>();
    private readonly IRefreshTokenGenerator _generator = Substitute.For<IRefreshTokenGenerator>();
    private readonly IPasswordHasher<Customer> _realHasher =
        new PasswordHasher<Customer>(Options.Create(new PasswordHasherOptions { IterationCount = 1000 }));
    private readonly FakeTimeProvider _time = new(Now);
    private readonly JwtOptions _jwt = new();
    private readonly ILogger<LoginHandler> _logger = Substitute.For<ILogger<LoginHandler>>();

    public LoginHandlerTests()
    {
        _generator.NewToken().Returns(RawToken);
    }

    private LoginHandler Sut(IPasswordHasher<Customer>? hasher = null)
    {
        var key = new RsaSecurityKey(RSA.Create(2048));
        var issuer = new JwtTokenIssuer(key, Options.Create(_jwt), _time);
        hasher ??= _realHasher;
        return new LoginHandler(_customers, _refreshTokens, hasher, new DummyPasswordHash(hasher), issuer, _generator,
            Options.Create(_jwt), _time, _logger);
    }

    private Customer StoreCustomer(string password = Password, string email = "maria@example.com")
    {
        var hash = _realHasher.HashPassword(null!, PasswordHashing.Normalize(password));
        Cpf.TryCreate("529.982.247-25", out var cpf);
        var customer = Customer.Create("Maria Silva", cpf!, email, new DateOnly(1990, 1, 1), 1000m, hash, _time).Value!;
        _customers.GetByEmailAsync(customer.Email, Arg.Any<CancellationToken>()).Returns(customer);
        return customer;
    }

    [Fact]
    public async Task HandleAsync_ValidCredentials_ReturnsAccessTokenForCustomer()
    {
        // Arrange
        var customer = StoreCustomer();

        // Act
        var result = await Sut().HandleAsync(new LoginRequest("maria@example.com", Password), CancellationToken.None);

        // Assert
        var success = Assert.IsType<LoginResult.Success>(result);
        Assert.Equal(customer.Id.ToString(), new JsonWebTokenHandler().ReadJsonWebToken(success.AccessToken).Subject);
        Assert.Equal(900, success.ExpiresInSeconds);
        Assert.Equal(RawToken, success.RefreshToken);
        Assert.Equal(Now.AddHours(24), success.RefreshExpiresAt);
    }

    [Fact]
    public async Task HandleAsync_ValidCredentials_StoresOnlyHashOfRefreshToken()
    {
        // Arrange
        var customer = StoreCustomer();
        RefreshToken? saved = null;
        await _refreshTokens.AddAsync(Arg.Do<RefreshToken>(t => saved = t), Arg.Any<CancellationToken>());

        // Act
        await Sut().HandleAsync(new LoginRequest("maria@example.com", Password), CancellationToken.None);

        // Assert
        Assert.NotNull(saved);
        Assert.Equal(RefreshTokenHashing.Hash(RawToken), saved.TokenHash);
        Assert.NotEqual(RawToken, saved.TokenHash);
        Assert.Equal(Now.AddHours(24), saved.ExpiresAt);
        Assert.NotEqual(Guid.Empty, saved.FamilyId);
        Assert.Equal(customer.Id, saved.CustomerId);
        await _refreshTokens.Received(1).AddAsync(saved, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WrongPassword_ReturnsUnauthorizedAndSavesNothing()
    {
        // Arrange
        StoreCustomer();

        // Act
        var result = await Sut().HandleAsync(new LoginRequest("maria@example.com", "another-long-password-x"),
            CancellationToken.None);

        // Assert
        Assert.IsType<LoginResult.Unauthorized>(result);
        await _refreshTokens.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task HandleAsync_UnknownEmail_StillVerifiesAgainstDummyHashAndReturnsUnauthorized()
    {
        // Arrange
        var hasher = Substitute.For<IPasswordHasher<Customer>>();
        _customers.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((Customer?)null);

        // Act
        var result = await Sut(hasher).HandleAsync(new LoginRequest("nobody@example.com", Password),
            CancellationToken.None);

        // Assert
        Assert.IsType<LoginResult.Unauthorized>(result);
        hasher.Received(1).VerifyHashedPassword(Arg.Any<Customer>(), Arg.Any<string>(), Arg.Any<string>());
        await _refreshTokens.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task HandleAsync_UnknownEmailAndWrongPassword_ReturnEqualResults()
    {
        // Arrange
        StoreCustomer();
        var sut = Sut();

        // Act
        var unknown = await sut.HandleAsync(new LoginRequest("nobody@example.com", Password), CancellationToken.None);
        var wrong = await sut.HandleAsync(new LoginRequest("maria@example.com", "another-long-password-x"),
            CancellationToken.None);

        // Assert
        Assert.Equal(unknown, wrong);
    }

    [Fact]
    public async Task HandleAsync_PasswordWithTrailingSpace_ReturnsUnauthorized()
    {
        // Arrange
        StoreCustomer();

        // Act
        var result = await Sut().HandleAsync(new LoginRequest("maria@example.com", Password + " "),
            CancellationToken.None);

        // Assert
        Assert.IsType<LoginResult.Unauthorized>(result);
    }

    [Theory]
    [InlineData("café-password-long-enough", "café-password-long-enough")]
    [InlineData("café-password-long-enough", "café-password-long-enough")]
    public async Task HandleAsync_EquivalentUnicodeForms_ReturnsSuccess(string registered, string attempt)
    {
        // Arrange
        StoreCustomer(registered);

        // Act
        var result = await Sut().HandleAsync(new LoginRequest("maria@example.com", attempt), CancellationToken.None);

        // Assert
        Assert.IsType<LoginResult.Success>(result);
    }

    [Fact]
    public async Task HandleAsync_EmailWithDifferentCaseAndSpaces_ReturnsSuccess()
    {
        // Arrange
        StoreCustomer();

        // Act
        var result = await Sut().HandleAsync(new LoginRequest("  Maria@Example.COM ", Password),
            CancellationToken.None);

        // Assert
        Assert.IsType<LoginResult.Success>(result);
    }

    [Theory]
    [InlineData(null, Password)]
    [InlineData("", Password)]
    [InlineData("   ", Password)]
    [InlineData("maria@example.com", null)]
    [InlineData("maria@example.com", "")]
    [InlineData(null, null)]
    public async Task HandleAsync_MissingOrEmptyFields_ReturnsUnauthorizedWithoutTouchingRepositories(
        string? email, string? password)
    {
        // Arrange
        StoreCustomer();

        // Act
        var result = await Sut().HandleAsync(new LoginRequest(email, password), CancellationToken.None);

        // Assert
        Assert.IsType<LoginResult.Unauthorized>(result);
        await _customers.DidNotReceiveWithAnyArgs().GetByEmailAsync(default!, default);
        await _refreshTokens.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Theory]
    [InlineData(Password)]
    [InlineData("another-long-password-x")]
    public async Task HandleAsync_AnyOutcome_NeverLogsEmailOrPassword(string password)
    {
        // Arrange
        StoreCustomer();

        // Act
        await Sut().HandleAsync(new LoginRequest("maria@example.com", password), CancellationToken.None);

        // Assert
        var rendered = _logger.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(c => c.GetArguments()[2]!.ToString()!)
            .ToList();
        Assert.NotEmpty(rendered);
        Assert.All(rendered, text =>
        {
            Assert.DoesNotContain("maria@example.com", text);
            Assert.DoesNotContain(password, text);
        });
    }
}

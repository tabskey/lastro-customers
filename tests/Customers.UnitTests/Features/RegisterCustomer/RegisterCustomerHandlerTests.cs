using Customers.Api.Domain;
using Customers.Api.Features.RegisterCustomer;

using MassTransit;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Customers.UnitTests.Features.RegisterCustomer;

public class RegisterCustomerHandlerTests
{
    private const string PlainPassword = "the-password-is-long-enough";
    private const string Hash = "hashed-by-hasher";

    private readonly ICustomerRepository _repository = Substitute.For<ICustomerRepository>();
    private readonly IPasswordHasher<Customer> _hasher = Substitute.For<IPasswordHasher<Customer>>();
    private readonly IPublishEndpoint _publisher = Substitute.For<IPublishEndpoint>();
    private readonly IBreachedPasswordChecker _checker = Substitute.For<IBreachedPasswordChecker>();
    private readonly FakeTimeProvider _time =
        new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

    public RegisterCustomerHandlerTests()
    {
        _hasher.HashPassword(Arg.Any<Customer>(), PlainPassword).Returns(Hash);
        _repository.ExistsAsync(Arg.Any<Cpf>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        _repository.AddAsync(Arg.Any<Customer>(), Arg.Any<CancellationToken>()).Returns(true);
    }

    private RegisterCustomerHandler Sut() => new(_repository, _hasher, _time, _publisher, _checker);

    private static RegisterCustomerRequest ValidRequest() => new(
        "Maria Silva", "529.982.247-25", "  Maria@Example.COM ", new DateOnly(1990, 1, 1), 1000m, PlainPassword);

    private void AssertRepositoryUntouched()
    {
        _repository.DidNotReceiveWithAnyArgs().ExistsAsync(default!, default!, default);
        _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task HandleAsync_InvalidRequest_ReturnsValidationProblemWithoutTouchingRepository()
    {
        // Arrange
        var request = new RegisterCustomerRequest(null, "123", "abc", null, null, null);

        // Act
        var result = await Sut().HandleAsync(request, CancellationToken.None);

        // Assert
        var problem = Assert.IsType<ValidationProblem>(result);
        Assert.Equal(400, problem.StatusCode);
        Assert.Equivalent(new[] { "name", "cpf", "email", "birthDate", "monthlyIncome", "password" },
            problem.ProblemDetails.Errors.Keys);
        AssertRepositoryUntouched();
    }

    [Fact]
    public async Task HandleAsync_Underage_ReturnsBirthDateValidationProblem()
    {
        // Arrange: turns 18 the day after the fixed clock date
        var request = ValidRequest() with { BirthDate = new DateOnly(2008, 6, 16) };

        // Act
        var result = await Sut().HandleAsync(request, CancellationToken.None);

        // Assert
        var problem = Assert.IsType<ValidationProblem>(result);
        Assert.Contains("birthDate", problem.ProblemDetails.Errors.Keys);
        AssertRepositoryUntouched();
    }

    [Fact]
    public async Task HandleAsync_NegativeIncome_ReturnsMonthlyIncomeValidationProblem()
    {
        // Arrange
        var request = ValidRequest() with { MonthlyIncome = -0.01m };

        // Act
        var result = await Sut().HandleAsync(request, CancellationToken.None);

        // Assert
        var problem = Assert.IsType<ValidationProblem>(result);
        Assert.Contains("monthlyIncome", problem.ProblemDetails.Errors.Keys);
        AssertRepositoryUntouched();
    }

    [Fact]
    public async Task HandleAsync_CpfOrEmailAlreadyExists_ReturnsConflictAndDoesNotAdd()
    {
        // Arrange
        _repository.ExistsAsync(Arg.Any<Cpf>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

        // Act
        var result = await Sut().HandleAsync(ValidRequest(), CancellationToken.None);

        // Assert
        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(409, problem.StatusCode);
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task HandleAsync_AddReportsUniqueViolation_ReturnsConflict()
    {
        // Arrange
        _repository.AddAsync(Arg.Any<Customer>(), Arg.Any<CancellationToken>()).Returns(false);

        // Act
        var result = await Sut().HandleAsync(ValidRequest(), CancellationToken.None);

        // Assert
        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(409, problem.StatusCode);
    }

    [Fact]
    public async Task HandleAsync_ValidRequest_ReturnsCreatedWithLocationAndId()
    {
        // Arrange
        Customer? added = null;
        _repository.AddAsync(Arg.Do<Customer>(c => added = c), Arg.Any<CancellationToken>()).Returns(true);

        // Act
        var result = await Sut().HandleAsync(ValidRequest(), CancellationToken.None);

        // Assert
        var created = Assert.IsType<Created<RegisterCustomerResponse>>(result);
        Assert.NotNull(added);
        Assert.Equal(added.Id, created.Value!.Id);
        Assert.Equal($"/api/v1/clientes/{added.Id}", created.Location);
    }

    [Fact]
    public async Task HandleAsync_ValidRequest_StoresHashedPasswordAndNormalizedEmail()
    {
        // Arrange
        Customer? added = null;
        _repository.AddAsync(Arg.Do<Customer>(c => added = c), Arg.Any<CancellationToken>()).Returns(true);

        // Act
        await Sut().HandleAsync(ValidRequest(), CancellationToken.None);

        // Assert
        Assert.NotNull(added);
        Assert.Equal(Hash, added.PasswordHash);
        Assert.NotEqual(PlainPassword, added.PasswordHash);
        Assert.Equal("maria@example.com", added.Email);
        Assert.Equal("52998224725", added.Cpf.Digits);
    }

    [Fact]
    public async Task HandleAsync_ValidRequest_ChecksExistenceWithNormalizedEmail()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;

        // Act
        await Sut().HandleAsync(ValidRequest(), ct);

        // Assert
        await _repository.Received(1).ExistsAsync(
            Arg.Is<Cpf>(c => c.Digits == "52998224725"), "maria@example.com", ct);
    }
}

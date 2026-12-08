using Customers.Api.Domain;
using Customers.Api.Features.RegisterCustomer;

using MassTransit;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Customers.UnitTests.Features.RegisterCustomer;

public class RegisterCustomerBreachCheckTests
{
    private const string Password = "the-password-is-long-enough";

    private readonly ICustomerRepository _repository = Substitute.For<ICustomerRepository>();
    private readonly IPasswordHasher<Customer> _hasher = Substitute.For<IPasswordHasher<Customer>>();
    private readonly IPublishEndpoint _publisher = Substitute.For<IPublishEndpoint>();
    private readonly IBreachedPasswordChecker _checker = Substitute.For<IBreachedPasswordChecker>();
    private readonly FakeTimeProvider _time =
        new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

    public RegisterCustomerBreachCheckTests()
    {
        _hasher.HashPassword(Arg.Any<Customer>(), Arg.Any<string>()).Returns("hash");
        _repository.ExistsAsync(Arg.Any<Cpf>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        _repository.AddAsync(Arg.Any<Customer>(), Arg.Any<CancellationToken>()).Returns(true);
        _checker.IsBreachedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
    }

    private RegisterCustomerHandler Sut() => new(_repository, _hasher, _time, _publisher, _checker);

    private static RegisterCustomerRequest Request(string? password = Password) => new(
        "Maria Silva", "529.982.247-25", "maria@example.com", new DateOnly(1990, 1, 1), 1000m, password);

    [Fact]
    public async Task HandleAsync_BreachedPassword_ReturnsValidationProblemAndDoesNothingElse()
    {
        // Arrange
        _checker.IsBreachedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

        // Act
        var result = await Sut().HandleAsync(Request(), CancellationToken.None);

        // Assert
        var problem = Assert.IsType<ValidationProblem>(result);
        Assert.Equal(400, problem.StatusCode);
        var error = Assert.Single(problem.ProblemDetails.Errors);
        Assert.Equal("password", error.Key);
        Assert.Equal(["Esta senha apareceu em vazamentos de dados. Escolha outra."], error.Value);
        _hasher.DidNotReceiveWithAnyArgs().HashPassword(default!, default!);
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        Assert.Empty(_publisher.ReceivedCalls());
    }

    [Fact]
    public async Task HandleAsync_PasswordNotBreached_ReturnsCreated()
    {
        // Arrange

        // Act
        var result = await Sut().HandleAsync(Request(), CancellationToken.None);

        // Assert
        Assert.IsType<Created<RegisterCustomerResponse>>(result);
    }

    [Fact]
    public async Task HandleAsync_PasswordWithDecomposedAccentAndLeadingSpace_CheckerReceivesNfcUntrimmed()
    {
        // Arrange
        var decomposed = " café-com-leite-1234";
        var expected = " café-com-leite-1234";

        // Act
        await Sut().HandleAsync(Request(decomposed), CancellationToken.None);

        // Assert
        await _checker.Received(1).IsBreachedAsync(expected, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_InvalidRequest_DoesNotCallChecker()
    {
        // Arrange
        var request = new RegisterCustomerRequest(null, "123", "abc", null, null, "short");

        // Act
        await Sut().HandleAsync(request, CancellationToken.None);

        // Assert
        await _checker.DidNotReceiveWithAnyArgs().IsBreachedAsync(default!, default);
    }
}

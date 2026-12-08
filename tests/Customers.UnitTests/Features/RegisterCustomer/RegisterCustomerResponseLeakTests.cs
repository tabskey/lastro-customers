using System.Text.Json;

using Customers.Api.Domain;
using Customers.Api.Features.RegisterCustomer;

using MassTransit;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Customers.UnitTests.Features.RegisterCustomer;

public class RegisterCustomerResponseLeakTests
{
    private const string Secret = "S3cr3t-Pa55-xyz";

    private readonly ICustomerRepository _repository = Substitute.For<ICustomerRepository>();
    private readonly IPasswordHasher<Customer> _hasher = Substitute.For<IPasswordHasher<Customer>>();
    private readonly IPublishEndpoint _publisher = Substitute.For<IPublishEndpoint>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

    public RegisterCustomerResponseLeakTests()
    {
        _hasher.HashPassword(Arg.Any<Customer>(), Arg.Any<string>()).Returns("hashed-by-hasher");
        _repository.ExistsAsync(Arg.Any<Cpf>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        _repository.AddAsync(Arg.Any<Customer>(), Arg.Any<CancellationToken>()).Returns(true);
    }

    private RegisterCustomerHandler Sut() => new(_repository, _hasher, _time, _publisher, Substitute.For<IBreachedPasswordChecker>());

    private static RegisterCustomerRequest ValidRequest(string password = Secret) => new(
        "Maria Silva", "529.982.247-25", "maria@example.com", new DateOnly(1990, 1, 1), 1000m, password);

    [Fact]
    public async Task HandleAsync_Success_SerializedCreatedBodyDoesNotContainPassword()
    {
        // Arrange
        var request = ValidRequest();

        // Act
        var result = await Sut().HandleAsync(request, CancellationToken.None);

        // Assert
        var created = Assert.IsType<Created<RegisterCustomerResponse>>(result);
        var json = JsonSerializer.Serialize(created.Value);
        Assert.DoesNotContain(Secret, json);
        Assert.DoesNotContain("hashed-by-hasher", json);
    }

    [Theory]
    [InlineData("S3cr3t")] // too short
    [InlineData("ana@example.com")] // equals the e-mail below
    [InlineData("aaaaaaaaaaaaaaa")] // repeated character
    public async Task HandleAsync_InvalidPassword_SerializedValidationProblemDoesNotContainPassword(string password)
    {
        // Arrange
        var request = ValidRequest(password) with { Email = "ana@example.com" };

        // Act
        var result = await Sut().HandleAsync(request, CancellationToken.None);

        // Assert
        var problem = Assert.IsType<ValidationProblem>(result);
        Assert.Contains("password", problem.ProblemDetails.Errors.Keys);
        Assert.DoesNotContain(password, JsonSerializer.Serialize(problem.ProblemDetails));
    }

    [Fact]
    public async Task HandleAsync_TooLongPassword_SerializedValidationProblemDoesNotContainPassword()
    {
        // Arrange
        var password = string.Concat(Enumerable.Repeat("ab", 100));
        var request = ValidRequest(password);

        // Act
        var result = await Sut().HandleAsync(request, CancellationToken.None);

        // Assert
        var problem = Assert.IsType<ValidationProblem>(result);
        Assert.DoesNotContain(password, JsonSerializer.Serialize(problem.ProblemDetails));
    }

    [Fact]
    public async Task HandleAsync_ValidPasswordWithOtherDomainError_SerializedValidationProblemDoesNotContainPassword()
    {
        // Arrange: underage comes from the domain, not the validator
        var request = ValidRequest() with { BirthDate = new DateOnly(2020, 1, 1) };

        // Act
        var result = await Sut().HandleAsync(request, CancellationToken.None);

        // Assert
        var problem = Assert.IsType<ValidationProblem>(result);
        Assert.DoesNotContain(Secret, JsonSerializer.Serialize(problem.ProblemDetails));
    }

    [Theory]
    [InlineData("caf\u00e9-secreto-azul")] // composed
    [InlineData("cafe\u0301-secreto-azul")] // decomposed
    public async Task HandleAsync_EquivalentUnicodeForms_HashesTheSameNfcNormalizedPassword(string password)
    {
        // Arrange
        var request = ValidRequest(password);

        // Act
        await Sut().HandleAsync(request, CancellationToken.None);

        // Assert
        _hasher.Received(1).HashPassword(Arg.Any<Customer>(), "caf\u00e9-secreto-azul");
    }
}

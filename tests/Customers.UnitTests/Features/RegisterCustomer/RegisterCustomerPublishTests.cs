using Customers.Api.Domain;
using Customers.Api.Features.RegisterCustomer;

using Lastro.Contracts;

using MassTransit;
using MassTransit.Testing;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Customers.UnitTests.Features.RegisterCustomer;

public class RegisterCustomerPublishTests
{
    private readonly ICustomerRepository _repository = Substitute.For<ICustomerRepository>();
    private readonly IPasswordHasher<Customer> _hasher = Substitute.For<IPasswordHasher<Customer>>();
    private readonly IPublishEndpoint _publisher = Substitute.For<IPublishEndpoint>();
    private readonly IBreachedPasswordChecker _checker = Substitute.For<IBreachedPasswordChecker>();
    private readonly FakeTimeProvider _time =
        new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

    public RegisterCustomerPublishTests()
    {
        _hasher.HashPassword(Arg.Any<Customer>(), Arg.Any<string>()).Returns("hash");
        _repository.ExistsAsync(Arg.Any<Cpf>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        _repository.AddAsync(Arg.Any<Customer>(), Arg.Any<CancellationToken>()).Returns(true);
    }

    private static RegisterCustomerRequest ValidRequest() => new(
        "Maria Silva", "529.982.247-25", "maria@example.com", new DateOnly(1990, 1, 1), 1234.56m, "the-password-is-long-enough");

    [Fact]
    public async Task HandleAsync_ValidRequest_PublishesClienteCadastradoThroughHarness()
    {
        // Arrange
        await using var provider = new ServiceCollection().AddMassTransitTestHarness().BuildServiceProvider(true);
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            using var scope = provider.CreateScope();
            var sut = new RegisterCustomerHandler(_repository, _hasher, _time,
                scope.ServiceProvider.GetRequiredService<IPublishEndpoint>(), _checker);

            // Act
            var result = await sut.HandleAsync(ValidRequest(), CancellationToken.None);

            // Assert
            var created = Assert.IsType<Created<RegisterCustomerResponse>>(result);
            Assert.True(await harness.Published.Any<ClienteCadastrado>());
            var message = harness.Published.Select<ClienteCadastrado>().Single().Context.Message;
            Assert.Equal(created.Value!.Id, message.CustomerId);
            Assert.Equal("Maria Silva", message.Name);
            Assert.Equal("52998224725", message.Cpf);
            Assert.Equal(new DateOnly(1990, 1, 1), message.BirthDate);
            Assert.Equal(1234.56m, message.MonthlyIncome);
            Assert.Equal(_time.GetUtcNow(), message.OccurredAt);
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task HandleAsync_InvalidRequest_DoesNotPublish()
    {
        // Arrange
        var sut = new RegisterCustomerHandler(_repository, _hasher, _time, _publisher, _checker);
        var request = new RegisterCustomerRequest(null, "123", "abc", null, null, null);

        // Act
        await sut.HandleAsync(request, CancellationToken.None);

        // Assert
        await _publisher.DidNotReceiveWithAnyArgs().Publish<ClienteCadastrado>(default!, default);
    }

    [Fact]
    public async Task HandleAsync_Underage_DoesNotPublish()
    {
        // Arrange
        var sut = new RegisterCustomerHandler(_repository, _hasher, _time, _publisher, _checker);
        var request = ValidRequest() with { BirthDate = new DateOnly(2008, 6, 16) };

        // Act
        await sut.HandleAsync(request, CancellationToken.None);

        // Assert
        await _publisher.DidNotReceiveWithAnyArgs().Publish<ClienteCadastrado>(default!, default);
    }

    [Fact]
    public async Task HandleAsync_CpfOrEmailAlreadyExists_DoesNotPublish()
    {
        // Arrange
        _repository.ExistsAsync(Arg.Any<Cpf>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        var sut = new RegisterCustomerHandler(_repository, _hasher, _time, _publisher, _checker);

        // Act
        var result = await sut.HandleAsync(ValidRequest(), CancellationToken.None);

        // Assert
        Assert.Equal(409, Assert.IsType<ProblemHttpResult>(result).StatusCode);
        await _publisher.DidNotReceiveWithAnyArgs().Publish<ClienteCadastrado>(default!, default);
    }

    [Fact]
    public async Task HandleAsync_ValidRequest_PublishesBeforeAddAsync()
    {
        // Arrange
        var calls = new List<string>();
        _publisher.When(p => p.Publish(Arg.Any<ClienteCadastrado>(), Arg.Any<CancellationToken>()))
            .Do(_ => calls.Add("publish"));
        _repository.AddAsync(Arg.Any<Customer>(), Arg.Any<CancellationToken>())
            .Returns(_ => { calls.Add("add"); return true; });
        var sut = new RegisterCustomerHandler(_repository, _hasher, _time, _publisher, _checker);

        // Act
        await sut.HandleAsync(ValidRequest(), CancellationToken.None);

        // Assert
        Assert.Equal(new[] { "publish", "add" }, calls);
    }
}

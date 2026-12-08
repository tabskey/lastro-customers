using Customers.Api.Domain;
using Customers.Api.Features.RegisterCustomer;
using Customers.Api.Features.SeedDemoCustomers;
using Customers.Api.Infrastructure.Seed;

using MassTransit;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Customers.UnitTests.Infrastructure.Seed;

public class DemoSeedHostedServiceTests
{
    private readonly ICustomerRepository _repository = Substitute.For<ICustomerRepository>();
    private readonly ErrorCapture _logger = new();
    private int _seederResolutions;

    private DemoSeedHostedService Sut(bool? enabled)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ =>
        {
            _seederResolutions++;
            var handler = new RegisterCustomerHandler(_repository, new PasswordHasher<Customer>(),
                new FakeTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero)),
                Substitute.For<IPublishEndpoint>(), Substitute.For<IBreachedPasswordChecker>());
            return new DemoCustomersSeeder(handler, NullLogger<DemoCustomersSeeder>.Instance);
        });
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(enabled is null
                ? []
                : new Dictionary<string, string?> { ["Seed:Enabled"] = enabled.ToString() })
            .Build();
        var provider = services.BuildServiceProvider();
        return new DemoSeedHostedService(provider.GetRequiredService<IServiceScopeFactory>(), config, _logger);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task StartAsync_SeedDisabledOrMissing_NeverResolvesSeeder(bool? enabled)
    {
        // Arrange
        var sut = Sut(enabled);

        // Act
        await sut.StartAsync(CancellationToken.None);
        await sut.ExecuteTask!;

        // Assert
        Assert.Equal(0, _seederResolutions);
        await _repository.DidNotReceiveWithAnyArgs().ExistsAsync(default!, default!, default);
    }

    [Fact]
    public async Task StartAsync_SeedThrows_LogsOnlyExceptionTypeAndDoesNotThrow()
    {
        // Arrange
        _repository.ExistsAsync(Arg.Any<Cpf>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<bool>(_ => throw new InvalidOperationException("secret negado@lastro.dev 00000008095"));
        var sut = Sut(true);

        // Act
        await sut.StartAsync(CancellationToken.None);
        var ex = await Record.ExceptionAsync(() => sut.ExecuteTask!);

        // Assert
        Assert.Null(ex);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains(nameof(InvalidOperationException), entry.Text);
        Assert.DoesNotContain("secret", entry.Text);
        Assert.DoesNotContain("lastro.dev", entry.Text);
        Assert.DoesNotContain("00000008095", entry.Text);
        Assert.Null(entry.Exception);
    }

    private sealed class ErrorCapture : ILogger<DemoSeedHostedService>
    {
        public List<(LogLevel Level, string Text, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception), exception));
    }
}

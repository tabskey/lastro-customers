using Customers.Api.Domain;
using Customers.Api.Features.RegisterCustomer;
using Customers.Api.Features.SeedDemoCustomers;

using Lastro.Contracts;

using MassTransit;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Customers.UnitTests.Features.SeedDemoCustomers;

public class DemoCustomersSeederTests
{
    private const string BasicoCpf = "00000035068";

    // Bureau:DemoScores of lastro-proposals.
    private static readonly Dictionary<string, (string Cpf, int Score)> Bureau = new()
    {
        ["negado"] = ("00000008095", 80),
        ["basico"] = (BasicoCpf, 350),
        ["premium"] = ("00000082066", 820),
    };

    private readonly ICustomerRepository _repository = Substitute.For<ICustomerRepository>();
    private readonly IPublishEndpoint _publisher = Substitute.For<IPublishEndpoint>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly CapturingLogger _logger = new();

    public DemoCustomersSeederTests()
    {
        _repository.ExistsAsync(Arg.Any<Cpf>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        _repository.AddAsync(Arg.Any<Customer>(), Arg.Any<CancellationToken>()).Returns(true);
    }

    private DemoCustomersSeeder Sut() =>
        new(new RegisterCustomerHandler(_repository, new PasswordHasher<Customer>(), _time, _publisher,
            Substitute.For<IBreachedPasswordChecker>()), _logger);

    [Fact]
    public async Task SeedAsync_EmptyDatabase_RegistersThreeBureauCustomersAndPublishesEvents()
    {
        // Arrange
        var sut = Sut();

        // Act
        await sut.SeedAsync(CancellationToken.None);

        // Assert
        var added = _repository.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(ICustomerRepository.AddAsync))
            .Select(c => ((Customer)c.GetArguments()[0]!).Cpf.Digits)
            .ToList();
        Assert.Equivalent(Bureau.Values.Select(b => b.Cpf), added);
        Assert.Equal(3, added.Count);
        await _publisher.Received(3).Publish(Arg.Any<ClienteCadastrado>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SeedAsync_AllAlreadyExist_SkipsEverythingWithoutError()
    {
        // Arrange
        _repository.ExistsAsync(Arg.Any<Cpf>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        var sut = Sut();

        // Act
        var ex = await Record.ExceptionAsync(() => sut.SeedAsync(CancellationToken.None));

        // Assert
        Assert.Null(ex);
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _publisher.DidNotReceiveWithAnyArgs().Publish(default(ClienteCadastrado)!, default);
    }

    [Fact]
    public async Task SeedAsync_OnlyBasicoExists_RegistersNegadoAndPremium()
    {
        // Arrange
        _repository.ExistsAsync(Arg.Is<Cpf>(c => c.Digits == BasicoCpf), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        var sut = Sut();

        // Act
        await sut.SeedAsync(CancellationToken.None);

        // Assert
        await _repository.Received(2).AddAsync(Arg.Any<Customer>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Is<Customer>(c => c.Cpf.Digits == BasicoCpf),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void DemoCustomers_All_AreValidAndMatchBureauProfiles()
    {
        // Arrange
        var all = DemoCustomers.All;

        // Act
        var errors = all.ToDictionary(d => d.Profile, d => RegisterCustomerValidator.Validate(d.Request));

        // Assert
        Assert.Equivalent(Bureau.Keys, all.Select(d => d.Profile));
        foreach (var d in all)
        {
            Assert.Empty(errors[d.Profile]);
            Assert.Equal(Bureau[d.Profile].Cpf, d.Request.Cpf);
            Assert.Equal($"{d.Profile}@lastro.dev", d.Request.Email);
            Assert.True(d.Request.Password!.Length >= 15);
        }
        Assert.Equal([80, 350, 820], new[] { "negado", "basico", "premium" }.Select(p => Bureau[p].Score));
    }

    [Fact]
    public async Task SeedAsync_AnyOutcome_LogsNoPersonalData()
    {
        // Arrange
        var sut = Sut();

        // Act
        await sut.SeedAsync(CancellationToken.None); // creates
        _repository.ExistsAsync(Arg.Any<Cpf>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        await sut.SeedAsync(CancellationToken.None); // skips

        // Assert
        Assert.NotEmpty(_logger.Entries);
        var sensitive = DemoCustomers.All.SelectMany(d => new[]
        {
            d.Request.Name!, d.Request.Cpf!, d.Request.Email!, d.Request.Password!,
            Convert.ToUInt64(d.Request.Cpf).ToString("000\\.000\\.000\\-00"),
        });
        foreach (var entry in _logger.Entries)
            foreach (var s in sensitive)
                Assert.DoesNotContain(s, entry, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SeedAsync_HandlerRejectsRequest_ThrowsWithoutPersonalData()
    {
        // Arrange: clock before the demo birth dates makes every demo customer underage
        var early = new FakeTimeProvider(new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var sut = new DemoCustomersSeeder(
            new RegisterCustomerHandler(_repository, new PasswordHasher<Customer>(), early, _publisher,
                Substitute.For<IBreachedPasswordChecker>()), _logger);

        // Act
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.SeedAsync(CancellationToken.None));

        // Assert
        Assert.Contains("negado", ex.Message);
        foreach (var d in DemoCustomers.All)
        {
            Assert.DoesNotContain(d.Request.Name!, ex.Message);
            Assert.DoesNotContain(d.Request.Cpf!, ex.Message);
            Assert.DoesNotContain(d.Request.Email!, ex.Message);
            Assert.DoesNotContain(d.Request.Password!, ex.Message);
        }
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    private sealed class CapturingLogger : ILogger<DemoCustomersSeeder>
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var text = formatter(state, exception);
            if (state is IEnumerable<KeyValuePair<string, object?>> kv)
                text += " " + string.Join(" ", kv.Select(p => $"{p.Key}={p.Value}"));
            Entries.Add(text + exception);
        }
    }
}

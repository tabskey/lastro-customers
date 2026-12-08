using Customers.Api.Domain;
using Customers.Api.Infrastructure.Security;

using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Customers.UnitTests.Api;

public sealed class HibpHttpClientLoggingTests
{
    [Fact]
    public async Task IsBreachedAsync_RealProgramRegistration_NeverLogsRequestUrl()
    {
        // Arrange
        var logs = new CapturingLoggerProvider();
        await using var factory = new CustomersApiFactory().WithWebHostBuilder(b =>
        {
            b.UseSetting("PasswordBreachCheck:Enabled", "true");
            b.ConfigureTestServices(s =>
            {
                // Program uses Serilog, which ignores extra providers; swap the whole factory to capture everything.
                s.AddSingleton<ILoggerFactory>(LoggerFactory.Create(l => l.AddProvider(logs).SetMinimumLevel(LogLevel.Trace)));
                s.AddHttpClient<IBreachedPasswordChecker, HibpPasswordChecker>()
                    .ConfigurePrimaryHttpMessageHandler(() => new StubHandler());
            });
        });
        using var scope = factory.Services.CreateScope();
        var checker = scope.ServiceProvider.GetRequiredService<IBreachedPasswordChecker>();

        // Act
        await checker.IsBreachedAsync("a-long-password-1234", CancellationToken.None);

        // Assert
        Assert.DoesNotContain(logs.Messages, m => m.Contains("range/", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("") });
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly List<string> _messages = [];

        public IReadOnlyList<string> Messages
        {
            get { lock (_messages) return [.. _messages]; }
        }

        public ILogger CreateLogger(string categoryName) => new Capture(this);

        public void Dispose() { }

        private sealed class Capture(CapturingLoggerProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (owner._messages) owner._messages.Add(formatter(state, exception));
            }
        }
    }
}

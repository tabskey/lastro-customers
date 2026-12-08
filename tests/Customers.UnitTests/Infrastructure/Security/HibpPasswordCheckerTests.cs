using System.Security.Cryptography;
using System.Text;

using Customers.Api.Infrastructure.Security;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Customers.UnitTests.Infrastructure.Security;

public class HibpPasswordCheckerTests
{
    private const string Password = "password-de-teste-123";

    private static readonly string Hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(Password)));
    private static readonly string Prefix = Hash[..5];
    private static readonly string Suffix = Hash[5..];

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            return respond(request, ct);
        }
    }

    private sealed class ListLogger : ILogger<HibpPasswordChecker>
    {
        public List<(LogLevel Level, string Text)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception) + " " + exception));
    }

    private static Task<HttpResponseMessage> Body(string body, int status = 200) =>
        Task.FromResult(new HttpResponseMessage((System.Net.HttpStatusCode)status) { Content = new StringContent(body) });

    private static (HibpPasswordChecker Sut, StubHandler Handler, ListLogger Log) Build(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond, bool enabled = true)
    {
        var handler = new StubHandler(respond);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.pwnedpasswords.com/") };
        var log = new ListLogger();
        var options = Options.Create(new PasswordBreachCheckOptions { Enabled = enabled });
        return (new HibpPasswordChecker(http, options, log), handler, log);
    }

    private static (HibpPasswordChecker Sut, StubHandler Handler, ListLogger Log) BuildWithBody(string body) =>
        Build((_, _) => Body(body));

    [Fact]
    public async Task IsBreachedAsync_Password_RequestsRangeWithFiveCharUppercaseSha1Prefix()
    {
        // Arrange
        var (sut, handler, _) = BuildWithBody("");

        // Act
        await sut.IsBreachedAsync(Password, CancellationToken.None);

        // Assert
        var request = Assert.Single(handler.Requests);
        Assert.Equal(5, Prefix.Length);
        Assert.EndsWith("range/" + Prefix, request.RequestUri!.AbsoluteUri);
        Assert.DoesNotContain(Suffix, request.RequestUri.AbsoluteUri);
    }

    [Fact]
    public async Task IsBreachedAsync_Password_SendsAddPaddingHeader()
    {
        // Arrange
        var (sut, handler, _) = BuildWithBody("");

        // Act
        await sut.IsBreachedAsync(Password, CancellationToken.None);

        // Assert
        var request = Assert.Single(handler.Requests);
        Assert.True(request.Headers.TryGetValues("Add-Padding", out var values));
        Assert.Equal("true", Assert.Single(values!));
    }

    [Fact]
    public async Task IsBreachedAsync_SuffixWithPositiveCount_ReturnsTrue()
    {
        // Arrange
        var (sut, _, _) = BuildWithBody($"0018A45C4D1DEF81644B54AB7F969B88D65:1\r\n{Suffix}:3\r\n00D4F6E8FA6EECAD2A3AA415EEC418D38EC:2\r\n");

        // Act
        var breached = await sut.IsBreachedAsync(Password, CancellationToken.None);

        // Assert
        Assert.True(breached);
    }

    [Fact]
    public async Task IsBreachedAsync_SuffixWithZeroCount_ReturnsFalse()
    {
        // Arrange
        var (sut, _, _) = BuildWithBody($"{Suffix}:0\r\n");

        // Act
        var breached = await sut.IsBreachedAsync(Password, CancellationToken.None);

        // Assert
        Assert.False(breached);
    }

    [Fact]
    public async Task IsBreachedAsync_SuffixAbsent_ReturnsFalse()
    {
        // Arrange
        var (sut, _, _) = BuildWithBody("0018A45C4D1DEF81644B54AB7F969B88D65:1\r\n00D4F6E8FA6EECAD2A3AA415EEC418D38EC:2\r\n");

        // Act
        var breached = await sut.IsBreachedAsync(Password, CancellationToken.None);

        // Assert
        Assert.False(breached);
    }

    [Fact]
    public async Task IsBreachedAsync_LowercaseSuffixInResponse_ReturnsTrue()
    {
        // Arrange
        var (sut, _, _) = BuildWithBody($"{Suffix.ToLowerInvariant()}:7\r\n");

        // Act
        var breached = await sut.IsBreachedAsync(Password, CancellationToken.None);

        // Assert
        Assert.True(breached);
    }

    [Fact]
    public async Task IsBreachedAsync_ServiceUnavailable_FailsOpenAndLogsOneWarning()
    {
        // Arrange
        var (sut, _, log) = Build((_, _) => Body("", 503));

        // Act
        var breached = await sut.IsBreachedAsync(Password, CancellationToken.None);

        // Assert
        Assert.False(breached);
        Assert.Equal(LogLevel.Warning, Assert.Single(log.Entries).Level);
    }

    [Fact]
    public async Task IsBreachedAsync_HttpRequestException_FailsOpenAndLogsOneWarning()
    {
        // Arrange
        var (sut, _, log) = Build((_, _) => throw new HttpRequestException("boom"));

        // Act
        var breached = await sut.IsBreachedAsync(Password, CancellationToken.None);

        // Assert
        Assert.False(breached);
        Assert.Equal(LogLevel.Warning, Assert.Single(log.Entries).Level);
    }

    [Fact]
    public async Task IsBreachedAsync_TimeoutNotCausedByCaller_FailsOpenAndLogsOneWarning()
    {
        // Arrange
        var (sut, _, log) = Build((_, _) => throw new TaskCanceledException("timeout"));

        // Act
        var breached = await sut.IsBreachedAsync(Password, CancellationToken.None);

        // Assert
        Assert.False(breached);
        Assert.Equal(LogLevel.Warning, Assert.Single(log.Entries).Level);
    }

    [Fact]
    public async Task IsBreachedAsync_CallerTokenCancelled_ThrowsOperationCanceledException()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var (sut, _, _) = Build((_, ct) =>
        {
            cts.Cancel();
            ct.ThrowIfCancellationRequested();
            return Body("");
        });

        // Act
        var act = () => sut.IsBreachedAsync(Password, cts.Token);

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(act);
    }

    [Fact]
    public async Task IsBreachedAsync_Disabled_MakesNoRequestAndReturnsFalse()
    {
        // Arrange
        var (sut, handler, _) = Build((_, _) => Body($"{Suffix}:3"), enabled: false);

        // Act
        var breached = await sut.IsBreachedAsync(Password, CancellationToken.None);

        // Assert
        Assert.False(breached);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IsBreachedAsync_AnyOutcome_LogsNeverContainPasswordHashOrSuffix(bool throwsWithPasswordInMessage)
    {
        // Arrange
        var (sut, _, log) = Build((_, _) => throwsWithPasswordInMessage
            ? throw new HttpRequestException($"failed for {Password}")
            : Body($"{Suffix}:3", 503));

        // Act
        await sut.IsBreachedAsync(Password, CancellationToken.None);

        // Assert
        Assert.NotEmpty(log.Entries);
        foreach (var (_, text) in log.Entries)
        {
            Assert.DoesNotContain(Password, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(Hash, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(Suffix, text, StringComparison.OrdinalIgnoreCase);
        }
    }
}

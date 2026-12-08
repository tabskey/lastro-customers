using System.Security.Cryptography;
using System.Text;

using Customers.Api.Domain;

using Microsoft.Extensions.Options;

namespace Customers.Api.Infrastructure.Security;

public sealed class HibpPasswordChecker(
    HttpClient http, IOptions<PasswordBreachCheckOptions> options, ILogger<HibpPasswordChecker> logger)
    : IBreachedPasswordChecker
{
    public async Task<bool> IsBreachedAsync(string password, CancellationToken ct)
    {
        var settings = options.Value;
        if (!settings.Enabled) return false;

        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "range/" + hash[..5]);
            request.Headers.Add("Add-Padding", "true");
            using var response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                Unavailable(((int)response.StatusCode).ToString());
                return false;
            }

            var body = await response.Content.ReadAsStringAsync(timeout.Token);
            var suffix = hash[5..];
            foreach (var line in body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = line.Split(':');
                if (parts.Length == 2 && parts[0].Equals(suffix, StringComparison.OrdinalIgnoreCase)
                    && long.TryParse(parts[1], out var count) && count > 0)
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception e) when (e is HttpRequestException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            // Fail-open: the local blocklist and minimum length still apply; sign-up must not depend on a third party's uptime.
            Unavailable(e.GetType().Name);
            return false;
        }
    }

    private void Unavailable(string errorType) =>
        logger.LogWarning("Breached password check unavailable: {ErrorType}", errorType);
}

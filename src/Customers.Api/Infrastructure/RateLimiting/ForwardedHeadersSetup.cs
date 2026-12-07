using Microsoft.AspNetCore.HttpOverrides;

namespace Customers.Api.Infrastructure.RateLimiting;

public static class ForwardedHeadersSetup
{
    public static void Configure(ForwardedHeadersOptions options, IReadOnlyList<string> knownNetworks)
    {
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();

        // Empty proxy/network lists mean "trust every proxy" in ASP.NET, so with none configured we disable the header.
        if (knownNetworks.Count == 0)
        {
            options.ForwardedHeaders = ForwardedHeaders.None;
            return;
        }

        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
        foreach (var cidr in knownNetworks)
        {
            // Set host bits (10.0.0.5/8) are rejected too: they would silently trust a different range than intended.
            if (!System.Net.IPNetwork.TryParse(cidr, out var network)
                || !System.Net.IPAddress.Parse(cidr[..cidr.IndexOf('/')]).Equals(network.BaseAddress))
            {
                throw new InvalidOperationException($"ForwardedHeaders:KnownNetworks contains invalid CIDR '{cidr}'.");
            }

            options.KnownIPNetworks.Add(network);
        }
    }
}

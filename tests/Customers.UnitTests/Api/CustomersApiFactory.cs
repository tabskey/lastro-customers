using System.Security.Cryptography;

using Customers.Api.Domain;
using Customers.Api.Infrastructure.Security;

using MassTransit;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

using NSubstitute;

namespace Customers.UnitTests.Api;

public sealed class CustomersApiFactory : WebApplicationFactory<Program>
{
    private readonly string _keyPath = Path.Combine(Path.GetTempPath(), $"lastro-test-{Guid.NewGuid():N}.pem");

    public ICustomerRepository Repository { get; } = Substitute.For<ICustomerRepository>();

    public CustomersApiFactory()
    {
        using var rsa = RSA.Create(2048);
        File.WriteAllText(_keyPath, rsa.ExportPkcs8PrivateKeyPem());
    }

    public string IssueToken(Guid customerId) =>
        Services.GetRequiredService<JwtTokenIssuer>().Issue(customerId, "Nome");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("RabbitMq:Host", "rabbit.invalid");
        builder.UseSetting("RabbitMq:Username", "guest");
        builder.UseSetting("RabbitMq:Password", "guest");
        builder.UseSetting("ConnectionStrings:Customers",
            "Server=127.0.0.1,1;Database=x;User Id=x;Password=x;Connect Timeout=1;TrustServerCertificate=True");
        builder.UseSetting("Jwt:PrivateKeyPath", _keyPath);
        builder.UseSetting("PasswordBreachCheck:Enabled", "false");
        builder.ConfigureTestServices(services =>
        {
            services.AddScoped(_ => Repository);
            services.AddMassTransitTestHarness();
            // /health must never open real SQL/RabbitMQ connections.
            services.Configure<HealthCheckServiceOptions>(o => o.Registrations.Clear());
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && File.Exists(_keyPath)) File.Delete(_keyPath);
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;

using Customers.Api.Domain;

using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

namespace Customers.UnitTests.Api;

public class GetCustomerByIdAuthTests(CustomersApiFactory factory) : IClassFixture<CustomersApiFactory>
{
    private const string RawCpf = "52998224725";
    private const string MaskedCpf = "***.***.***-25";

    private static Customer NewCustomer()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        Assert.True(Cpf.TryCreate(RawCpf, out var cpf));
        var result = Customer.Create("Maria Silva", cpf!, "maria@example.com", new DateOnly(1990, 5, 20), 1234.56m,
            "hashed-password", clock);
        Assert.True(result.IsSuccess);
        return result.Value!;
    }

    private HttpClient ClientWith(string? token)
    {
        var client = factory.CreateClient();
        if (token is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task GetById_NoToken_Returns401()
    {
        // Arrange
        using var client = ClientWith(null);

        // Act
        var response = await client.GetAsync($"/api/v1/clientes/{Guid.NewGuid()}");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetById_InvalidToken_Returns401()
    {
        // Arrange
        using var client = ClientWith("not.a.jwt");

        // Act
        var response = await client.GetAsync($"/api/v1/clientes/{Guid.NewGuid()}");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetById_TokenSignedWithOtherKey_Returns401()
    {
        // Arrange
        var id = Guid.NewGuid();
        using var rsa = RSA.Create(2048);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "lastro-customers",
            Audience = "lastro",
            TokenType = "JWT",
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256),
            Subject = new ClaimsIdentity([new Claim("sub", id.ToString())]),
        });
        using var client = ClientWith(token);

        // Act
        var response = await client.GetAsync($"/api/v1/clientes/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetById_TokenOfAnotherCustomer_Returns404()
    {
        // Arrange
        factory.Repository.ClearReceivedCalls();
        var routeId = Guid.NewGuid();
        using var client = ClientWith(factory.IssueToken(Guid.NewGuid()));

        // Act
        var response = await client.GetAsync($"/api/v1/clientes/{routeId}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
        await factory.Repository.DidNotReceive().GetByIdAsync(routeId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetById_OwnerToken_Returns200WithMaskedCpf()
    {
        // Arrange
        var customer = NewCustomer();
        factory.Repository.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        using var client = ClientWith(factory.IssueToken(customer.Id));

        // Act
        var response = await client.GetAsync($"/api/v1/clientes/{customer.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(customer.Id.ToString(), body);
        Assert.Contains(MaskedCpf, body);
        Assert.DoesNotContain(RawCpf, body);
    }

    [Fact]
    public async Task GetById_OwnerTokenButCustomerMissing_Returns404()
    {
        // Arrange
        var id = Guid.NewGuid();
        factory.Repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Customer?)null);
        using var client = ClientWith(factory.IssueToken(id));

        // Act
        var response = await client.GetAsync($"/api/v1/clientes/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_NoToken_Returns200()
    {
        // Arrange
        using var client = ClientWith(null);

        // Act
        var response = await client.GetAsync("/health");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Register_NoToken_IsNotUnauthorized()
    {
        // Arrange
        using var client = ClientWith(null);

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/clientes", new { });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_NoCookie_Returns401ProblemDetailsWithoutBearerChallenge()
    {
        // Arrange
        using var client = ClientWith(null);

        // Act
        var response = await client.PostAsync("/api/v1/auth/refresh", null);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(response.Headers.WwwAuthenticate);
        Assert.Contains("Sessão expirada", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Logout_NoToken_Returns204()
    {
        // Arrange
        using var client = ClientWith(null);

        // Act
        var response = await client.PostAsync("/api/v1/auth/logout", null);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}

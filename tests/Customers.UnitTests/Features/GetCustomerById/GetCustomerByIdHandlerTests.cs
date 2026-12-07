using Customers.Api.Domain;
using Customers.Api.Features.GetCustomerById;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Customers.UnitTests.Features.GetCustomerById;

public class GetCustomerByIdHandlerTests
{
    private const string RawCpf = "52998224725";
    private const string MaskedCpf = "***.***.***-25";

    private readonly ICustomerRepository _repository = Substitute.For<ICustomerRepository>();
    private readonly GetCustomerByIdHandler _handler;

    public GetCustomerByIdHandlerTests() => _handler = new GetCustomerByIdHandler(_repository);

    private static Customer NewCustomer()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        Assert.True(Cpf.TryCreate(RawCpf, out var cpf));
        var result = Customer.Create("Maria Silva", cpf!, "maria@example.com", new DateOnly(1990, 5, 20), 1234.56m,
            "hashed-password", clock);
        Assert.True(result.IsSuccess);
        return result.Value!;
    }

    [Fact]
    public async Task HandleAsync_CustomerExists_ReturnsOkWithAllFieldsMapped()
    {
        // Arrange
        var customer = NewCustomer();
        _repository.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);

        // Act
        var result = await _handler.HandleAsync(customer.Id, CancellationToken.None);

        // Assert
        var ok = Assert.IsType<Ok<CustomerResponse>>(result);
        var body = ok.Value!;
        Assert.Equal(customer.Id, body.Id);
        Assert.Equal("Maria Silva", body.Name);
        Assert.Equal("maria@example.com", body.Email);
        Assert.Equal(new DateOnly(1990, 5, 20), body.BirthDate);
        Assert.Equal(1234.56m, body.MonthlyIncome);
    }

    [Fact]
    public async Task HandleAsync_CustomerExists_ReturnsMaskedCpfOnly()
    {
        // Arrange
        var customer = NewCustomer();
        _repository.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);

        // Act
        var result = await _handler.HandleAsync(customer.Id, CancellationToken.None);

        // Assert
        var body = Assert.IsType<Ok<CustomerResponse>>(result).Value!;
        Assert.Equal(MaskedCpf, body.Cpf);
        Assert.DoesNotContain(RawCpf, body.Cpf);
        Assert.DoesNotContain("529.982.247", body.Cpf);
    }

    [Fact]
    public async Task HandleAsync_CustomerNotFound_ReturnsNotFoundWithoutBody()
    {
        // Arrange
        var id = Guid.NewGuid();
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Customer?)null);

        // Act
        var result = await _handler.HandleAsync(id, CancellationToken.None);

        // Assert
        Assert.IsType<NotFound>(result);
    }

    [Fact]
    public async Task HandleAsync_AnyId_PassesIdAndCancellationTokenToRepository()
    {
        // Arrange
        var id = Guid.NewGuid();
        using var cts = new CancellationTokenSource();
        _repository.GetByIdAsync(id, cts.Token).Returns((Customer?)null);

        // Act
        await _handler.HandleAsync(id, cts.Token);

        // Assert
        await _repository.Received(1).GetByIdAsync(id, cts.Token);
    }

    [Fact]
    public void CustomerResponse_Shape_DoesNotExposePasswordHash()
    {
        // Arrange
        var properties = typeof(CustomerResponse).GetProperties().Select(p => p.Name).ToList();

        // Act
        var hasHash = properties.Any(n => n.Contains("Password", StringComparison.OrdinalIgnoreCase));

        // Assert
        Assert.False(hasHash);
        Assert.DoesNotContain("PasswordHash", properties);
        Assert.Equal(["Id", "Name", "Cpf", "Email", "BirthDate", "MonthlyIncome"], properties);
    }
}

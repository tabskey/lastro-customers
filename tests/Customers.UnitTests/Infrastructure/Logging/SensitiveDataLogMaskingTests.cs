using Customers.Api.Domain;
using Customers.Api.Features.RegisterCustomer;
using Customers.Api.Infrastructure.Logging;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace Customers.UnitTests.Infrastructure.Logging;

public class SensitiveDataLogMaskingTests
{
    private const string Password = "S3cr3t-Pa55-xyz";
    private const string Name = "Maria Silva";
    private const string Email = "maria@example.com";
    private const string RawDigits = "52998224725";
    private const string RawFormatted = "529.982.247-25";
    private const string Masked = "***.***.***-25";
    private const string Hash = "AQAAAAIAAYagAAAAEHashValue";

    private static Customer NewCustomer()
    {
        Assert.True(Cpf.TryCreate(RawDigits, out var cpf));
        var result = Customer.Create(Name, cpf, Email, new DateOnly(1990, 5, 20), 1234.56m, Hash,
            new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        Assert.True(result.IsSuccess);
        return result.Value!;
    }

    private static RegisterCustomerRequest NewRequest() =>
        new(Name, RawFormatted, Email, new DateOnly(1990, 5, 20), 1234.56m, Password);

    private static (ILogger Logger, StringWriter Output) CreateLogger()
    {
        var output = new StringWriter();
        var logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Destructure.With(new SensitiveDataDestructuringPolicy())
            .Destructure.With(new CpfDestructuringPolicy())
            .WriteTo.TextWriter(new CpfMaskingFormatter(new RenderedCompactJsonFormatter()), output)
            .CreateLogger();
        return (logger, output);
    }

    // --- SensitiveDataDestructuringPolicy ---

    [Fact]
    public void TryDestructure_Customer_ReturnsStructureWithOnlyId()
    {
        // Arrange
        var policy = new SensitiveDataDestructuringPolicy();
        var factory = Substitute.For<ILogEventPropertyValueFactory>();
        var customer = NewCustomer();

        // Act
        var handled = policy.TryDestructure(customer, factory, out var result);

        // Assert
        Assert.True(handled);
        var structure = Assert.IsType<StructureValue>(result);
        var property = Assert.Single(structure.Properties);
        Assert.Equal("Id", property.Name);
        Assert.Equal(customer.Id, Assert.IsType<ScalarValue>(property.Value).Value);
    }

    [Fact]
    public void TryDestructure_RegisterCustomerRequest_ReturnsRedactedScalar()
    {
        // Arrange
        var policy = new SensitiveDataDestructuringPolicy();
        var factory = Substitute.For<ILogEventPropertyValueFactory>();

        // Act
        var handled = policy.TryDestructure(NewRequest(), factory, out var result);

        // Assert
        Assert.True(handled);
        Assert.Equal("[redacted]", Assert.IsType<ScalarValue>(result).Value);
    }

    [Theory]
    [InlineData("text")]
    [InlineData(42)]
    public void TryDestructure_OtherValue_ReturnsFalse(object value)
    {
        // Arrange
        var policy = new SensitiveDataDestructuringPolicy();
        var factory = Substitute.For<ILogEventPropertyValueFactory>();

        // Act
        var handled = policy.TryDestructure(value, factory, out var result);

        // Assert
        Assert.False(handled);
        Assert.Null(result);
    }

    // --- Full pipeline ---

    [Fact]
    public void Log_CustomerDestructured_OutputHasIdAndNoPersonalData()
    {
        // Arrange
        var (logger, output) = CreateLogger();
        var customer = NewCustomer();

        // Act
        logger.Information("saved {@Customer}", customer);

        // Assert
        var text = output.ToString();
        Assert.Contains(customer.Id.ToString(), text);
        Assert.DoesNotContain(Name, text);
        Assert.DoesNotContain(Email, text);
        Assert.DoesNotContain(RawDigits, text);
        Assert.DoesNotContain(RawFormatted, text);
        Assert.DoesNotContain(Masked, text);
        Assert.DoesNotContain(Hash, text);
    }

    [Theory]
    [InlineData("request {@Request}")]
    [InlineData("request {Request}")]
    public void Log_RequestWithOrWithoutDestructuring_OutputHasNoSensitiveData(string template)
    {
        // Arrange
        var (logger, output) = CreateLogger();

        // Act
        logger.Information(template, NewRequest());

        // Assert
        var text = output.ToString();
        Assert.DoesNotContain(Password, text);
        Assert.DoesNotContain(Email, text);
        Assert.DoesNotContain(Name, text);
        Assert.DoesNotContain(RawDigits, text);
        Assert.DoesNotContain(RawFormatted, text);
    }
}

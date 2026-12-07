using Customers.Api.Domain;
using Customers.Api.Infrastructure.Logging;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace Customers.UnitTests.Infrastructure.Logging;

public class CpfLogMaskingTests
{
    private const string RawDigits = "52998224725";
    private const string RawFormatted = "529.982.247-25";
    private const string Masked = "***.***.***-25";

    private static Cpf ValidCpf()
    {
        Assert.True(Cpf.TryCreate(RawDigits, out var cpf));
        return cpf;
    }

    private static (ILogger Logger, StringWriter Output) CreateLogger()
    {
        var output = new StringWriter();
        var logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Destructure.With(new CpfDestructuringPolicy())
            .WriteTo.TextWriter(new CpfMaskingFormatter(new RenderedCompactJsonFormatter()), output)
            .CreateLogger();
        return (logger, output);
    }

    private static void AssertNoRawCpf(string text)
    {
        Assert.DoesNotContain(RawDigits, text);
        Assert.DoesNotContain(RawFormatted, text);
    }

    // --- CpfDestructuringPolicy ---

    [Fact]
    public void TryDestructure_Cpf_ReturnsScalarWithMaskedValue()
    {
        // Arrange
        var policy = new CpfDestructuringPolicy();
        var factory = Substitute.For<ILogEventPropertyValueFactory>();

        // Act
        var handled = policy.TryDestructure(ValidCpf(), factory, out var result);

        // Assert
        Assert.True(handled);
        var scalar = Assert.IsType<ScalarValue>(result);
        Assert.Equal(Masked, scalar.Value);
    }

    [Theory]
    [InlineData("52998224725")]
    [InlineData(42)]
    public void TryDestructure_NonCpfValue_ReturnsFalse(object value)
    {
        // Arrange
        var policy = new CpfDestructuringPolicy();
        var factory = Substitute.For<ILogEventPropertyValueFactory>();

        // Act
        var handled = policy.TryDestructure(value, factory, out var result);

        // Assert
        Assert.False(handled);
        Assert.Null(result);
    }

    // --- Full pipeline: real logger + CpfMaskingFormatter ---

    [Fact]
    public void Log_CpfDestructured_OutputHasMaskedCpfOnly()
    {
        // Arrange
        var (logger, output) = CreateLogger();

        // Act
        logger.Information("cliente {@Cpf}", ValidCpf());

        // Assert
        var text = output.ToString();
        Assert.Contains(Masked, text);
        AssertNoRawCpf(text);
    }

    [Fact]
    public void Log_CpfAsToString_OutputHasMaskedCpfOnly()
    {
        // Arrange
        var (logger, output) = CreateLogger();

        // Act
        logger.Information("cliente {Cpf}", ValidCpf());

        // Assert
        var text = output.ToString();
        Assert.Contains(Masked, text);
        AssertNoRawCpf(text);
    }

    [Fact]
    public void Log_CustomerDestructured_OutputHasMaskedCpfOnly()
    {
        // Arrange
        var (logger, output) = CreateLogger();
        var result = Customer.Create("Maria Silva", ValidCpf(), "maria@example.com", new DateOnly(1990, 5, 20),
            1234.56m, "hash", new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        Assert.True(result.IsSuccess);

        // Act
        logger.Information("saved {@Customer}", result.Value);

        // Assert
        var text = output.ToString();
        Assert.Contains(Masked, text);
        AssertNoRawCpf(text);
    }

    [Fact]
    public void Log_LiteralMessageWithRawCpfs_MasksBothFormats()
    {
        // Arrange
        var (logger, output) = CreateLogger();

        // Act
        logger.Information("raw 52998224725 and 529.982.247-25");

        // Assert
        var text = output.ToString();
        Assert.Contains(Masked, text);
        AssertNoRawCpf(text);
    }

    [Fact]
    public void Log_SeveralCpfsInOneLine_MasksAll()
    {
        // Arrange
        var (logger, output) = CreateLogger();

        // Act
        logger.Information("a 52998224725 b 111.444.777-35 c 11144477735");

        // Assert
        var text = output.ToString();
        AssertNoRawCpf(text);
        Assert.DoesNotContain("11144477735", text);
        Assert.DoesNotContain("111.444.777-35", text);
        Assert.Contains(Masked, text);
        Assert.Contains("***.***.***-35", text);
    }

    [Fact]
    public void Log_SqlServerUniqueViolationException_OutputHasNoRawCpf()
    {
        // Arrange
        var (logger, output) = CreateLogger();
        var exception = new Exception(
            "Violation of UNIQUE KEY constraint 'IX_Customers_Cpf'. The duplicate key value is (52998224725).");

        // Act
        logger.Debug(exception, "save failed");

        // Assert
        var text = output.ToString();
        Assert.Contains("save failed", text);
        Assert.Contains(Masked, text);
        AssertNoRawCpf(text);
    }

    [Fact]
    public void Log_EfCoreStyleDebugMessageWithKeyValue_OutputHasNoRawCpf()
    {
        // Arrange
        var (logger, output) = CreateLogger();

        // Act
        logger.Debug("Executed DbCommand: INSERT INTO Customers (Cpf) VALUES ('{Cpf}')", RawDigits);

        // Assert
        AssertNoRawCpf(output.ToString());
    }

    [Theory]
    [InlineData("12345678900")] // fails checksum
    [InlineData("11987654321")] // phone-like, fails checksum
    public void Log_ElevenDigitsFailingChecksum_StaysUntouched(string number)
    {
        // Arrange
        Assert.False(Cpf.TryCreate(number, out _));
        var (logger, output) = CreateLogger();

        // Act
        logger.Information("value {Value} end", number);
        logger.Information("literal " + number + " end");

        // Assert
        var text = output.ToString();
        Assert.Contains(number, text);
        Assert.DoesNotContain("***.***.***", text);
    }

    [Theory]
    [InlineData("trace 6b52998224725f done")]
    [InlineData("id a52998224725 done")]
    [InlineData("id 52998224725z done")]
    [InlineData("id 152998224725 done")]
    public void Log_CpfGluedToLettersOrDigits_StaysUntouched(string message)
    {
        // Arrange
        var (logger, output) = CreateLogger();

        // Act
        logger.Information(message);

        // Assert
        var text = output.ToString();
        Assert.DoesNotContain("***.***.***", text);
        Assert.Contains(message.Split(' ')[1], text);
    }

    [Theory]
    [InlineData("line1\n52998224725 rest")]
    [InlineData("line1\r\n52998224725 rest")]
    [InlineData("\t529.982.247-25")]
    [InlineData("a\t52998224725")]
    [InlineData("\f52998224725")]
    [InlineData("\u000B52998224725")]
    [InlineData("\u001B529.982.247-25")]
    public void Log_ExceptionMessageWithCpfAfterControlChar_OutputHasNoRawCpf(string message)
    {
        // Arrange
        var (logger, output) = CreateLogger();

        // Act
        logger.Error(new Exception(message), "save failed");

        // Assert (JSON escapes control chars as backslash + n/t/r/f or \\uXXXX before the digits)
        var text = output.ToString();
        Assert.Contains(Masked, text);
        AssertNoRawCpf(text);
    }

    // --- CpfMaskingFormatter directly ---

    [Fact]
    public void Format_InnerOutputWithRawCpf_WritesMaskedAndPassesRestThrough()
    {
        // Arrange
        var inner = Substitute.For<Serilog.Formatting.ITextFormatter>();
        inner.When(f => f.Format(Arg.Any<LogEvent>(), Arg.Any<TextWriter>()))
            .Do(c => c.Arg<TextWriter>().Write("before 52998224725 after 529.982.247-25"));
        var formatter = new CpfMaskingFormatter(inner);
        var evt = new LogEvent(DateTimeOffset.UnixEpoch, LogEventLevel.Information, null,
            new Serilog.Parsing.MessageTemplateParser().Parse("x"), []);
        var writer = new StringWriter();

        // Act
        formatter.Format(evt, writer);

        // Assert
        Assert.Equal($"before {Masked} after {Masked}", writer.ToString());
    }

    [Fact]
    public void Format_CpfAfterEscapedNewline_IsMasked()
    {
        // Arrange
        var inner = Substitute.For<Serilog.Formatting.ITextFormatter>();
        inner.When(f => f.Format(Arg.Any<LogEvent>(), Arg.Any<TextWriter>()))
            .Do(c => c.Arg<TextWriter>().Write("x\\n52998224725"));
        var formatter = new CpfMaskingFormatter(inner);
        var evt = new LogEvent(DateTimeOffset.UnixEpoch, LogEventLevel.Information, null,
            new Serilog.Parsing.MessageTemplateParser().Parse("x"), []);
        var writer = new StringWriter();

        // Act
        formatter.Format(evt, writer);

        // Assert
        Assert.Equal("x\\n" + Masked, writer.ToString());
    }
}

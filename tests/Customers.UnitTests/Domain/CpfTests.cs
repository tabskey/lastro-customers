using Customers.Api.Domain;

namespace Customers.UnitTests.Domain;

public class CpfTests
{
    [Theory]
    [InlineData("529.982.247-25")]
    [InlineData("52998224725")]
    [InlineData("111.444.777-35")]
    [InlineData("11144477735")]
    [InlineData("000.000.006-04")] // first check digit: remainder < 2 gives 0
    [InlineData("000.000.037-00")] // both check digits: remainder < 2 gives 0
    [InlineData("00000003700")]
    public void IsValid_ValidCpf_ReturnsTrue(string cpf)
    {
        // Arrange
        // Act
        var result = Cpf.IsValid(cpf);

        // Assert
        Assert.True(result);
    }

    [Theory]
    [InlineData("529.982.247-35")] // wrong first digit
    [InlineData("52998224735")]
    [InlineData("529.982.247-26")] // wrong second digit
    [InlineData("52998224726")]
    [InlineData("111.444.777-45")]
    [InlineData("111.444.777-36")]
    [InlineData("000.000.006-14")]
    [InlineData("000.000.006-05")]
    [InlineData("000.000.037-10")]
    [InlineData("000.000.037-01")]
    public void IsValid_WrongCheckDigit_ReturnsFalse(string cpf)
    {
        // Arrange
        // Act
        var result = Cpf.IsValid(cpf);

        // Assert
        Assert.False(result);
    }

    [Theory]
    [InlineData("000.000.000-00")]
    [InlineData("111.111.111-11")]
    [InlineData("222.222.222-22")]
    [InlineData("333.333.333-33")]
    [InlineData("444.444.444-44")]
    [InlineData("555.555.555-55")]
    [InlineData("666.666.666-66")]
    [InlineData("777.777.777-77")]
    [InlineData("888.888.888-88")]
    [InlineData("999.999.999-99")]
    [InlineData("00000000000")]
    [InlineData("11111111111")]
    [InlineData("22222222222")]
    [InlineData("33333333333")]
    [InlineData("44444444444")]
    [InlineData("55555555555")]
    [InlineData("66666666666")]
    [InlineData("77777777777")]
    [InlineData("88888888888")]
    [InlineData("99999999999")]
    public void IsValid_RepeatedDigits_ReturnsFalse(string cpf)
    {
        // Arrange
        // Act
        var result = Cpf.IsValid(cpf);

        // Assert
        Assert.False(result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("5299822472")] // 10 digits
    [InlineData("529982247255")] // 12 digits
    [InlineData("529.982.247-2")]
    [InlineData("529.982.247-255")]
    [InlineData("529982247-25")] // partial formatting
    [InlineData("529.982.24725")]
    [InlineData("529,982,247-25")]
    [InlineData("529 982 247 25")]
    [InlineData(" 529.982.247-25")]
    [InlineData("529.982.247-25 ")]
    [InlineData("529.982.247-2A")]
    [InlineData("abcdefghijk")]
    [InlineData("529.982.247-2x")]
    public void IsValid_BadFormatOrEmpty_ReturnsFalse(string? cpf)
    {
        // Arrange
        // Act
        var result = Cpf.IsValid(cpf);

        // Assert
        Assert.False(result);
    }
}

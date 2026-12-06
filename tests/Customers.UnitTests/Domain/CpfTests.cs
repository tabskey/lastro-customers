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
    public void TryCreate_ValidCpf_ReturnsTrueWithCpf(string cpf)
    {
        // Arrange
        var input = cpf;

        // Act
        var result = Cpf.TryCreate(input, out var created);

        // Assert
        Assert.True(result);
        Assert.NotNull(created);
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
    public void TryCreate_WrongCheckDigit_ReturnsFalseAndNull(string cpf)
    {
        // Arrange
        var input = cpf;

        // Act
        var result = Cpf.TryCreate(input, out var created);

        // Assert
        Assert.False(result);
        Assert.Null(created);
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
    public void TryCreate_RepeatedDigits_ReturnsFalseAndNull(string cpf)
    {
        // Arrange
        var input = cpf;

        // Act
        var result = Cpf.TryCreate(input, out var created);

        // Assert
        Assert.False(result);
        Assert.Null(created);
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
    [InlineData("٥٢٩٩٨٢٢٤٧٢٥")] // non-ASCII Arabic-Indic digits
    public void TryCreate_BadFormatOrEmpty_ReturnsFalseAndNull(string? cpf)
    {
        // Arrange
        var input = cpf;

        // Act
        var result = Cpf.TryCreate(input, out var created);

        // Assert
        Assert.False(result);
        Assert.Null(created);
    }

    [Theory]
    [InlineData("529.982.247-25", "52998224725")]
    [InlineData("111.444.777-35", "11144477735")]
    public void TryCreate_MaskedAndPlainForms_NormalizeToSameEqualCpf(string masked, string plain)
    {
        // Arrange
        var maskedInput = masked;
        var plainInput = plain;

        // Act
        var okMasked = Cpf.TryCreate(maskedInput, out var fromMasked);
        var okPlain = Cpf.TryCreate(plainInput, out var fromPlain);

        // Assert
        Assert.True(okMasked);
        Assert.True(okPlain);
        Assert.Equal(plain, fromMasked!.Digits);
        Assert.Equal(plain, fromPlain!.Digits);
        Assert.Equal(fromMasked, fromPlain);
    }

    [Theory]
    [InlineData("529.982.247-25", "***.***.***-25")]
    [InlineData("11144477735", "***.***.***-35")]
    [InlineData("000.000.037-00", "***.***.***-00")]
    public void Masked_ValidCpf_HidesAllButLastTwoDigits(string cpf, string expected)
    {
        // Arrange
        Cpf.TryCreate(cpf, out var created);

        // Act
        var masked = created!.Masked;

        // Assert
        Assert.Equal(expected, masked);
    }

    [Theory]
    [InlineData("529.982.247-25", "***.***.***-25")]
    [InlineData("11144477735", "***.***.***-35")]
    public void ToString_ValidCpf_ReturnsMaskedWithoutFullDigits(string cpf, string expected)
    {
        // Arrange
        Cpf.TryCreate(cpf, out var created);

        // Act
        var text = created!.ToString();

        // Assert
        Assert.Equal(expected, text);
        Assert.DoesNotContain(created.Digits, text);
        Assert.DoesNotContain(created.Digits[..9], text);
    }
}

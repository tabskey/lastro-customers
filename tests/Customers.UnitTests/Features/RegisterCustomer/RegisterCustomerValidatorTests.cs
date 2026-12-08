using Customers.Api.Features.RegisterCustomer;

namespace Customers.UnitTests.Features.RegisterCustomer;

public class RegisterCustomerValidatorTests
{
    private static RegisterCustomerRequest ValidRequest() => new(
        "Maria Silva", "52998224725", "ana@example.com", new DateOnly(1990, 1, 1), 1000m, "the-password-is-long-enough");

    [Fact]
    public void Validate_ValidRequest_ReturnsNoErrors()
    {
        // Arrange
        var request = ValidRequest();

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_MaskedCpf_ReturnsNoErrors()
    {
        // Arrange
        var request = ValidRequest() with { Cpf = "529.982.247-25" };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_BlankName_ReturnsNameError(string? name)
    {
        // Arrange
        var request = ValidRequest() with { Name = name };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["name"], errors.Keys);
        Assert.NotEmpty(errors["name"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_BlankCpf_ReturnsCpfError(string? cpf)
    {
        // Arrange
        var request = ValidRequest() with { Cpf = cpf };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["cpf"], errors.Keys);
    }

    [Theory]
    [InlineData("12345678900")]
    [InlineData("11111111111")]
    [InlineData("abc")]
    [InlineData("5299822472")]
    public void Validate_InvalidCpf_ReturnsCpfError(string cpf)
    {
        // Arrange
        var request = ValidRequest() with { Cpf = cpf };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["cpf"], errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("a@")]
    [InlineData("@b.com")]
    public void Validate_BlankOrMalformedEmail_ReturnsEmailError(string? email)
    {
        // Arrange
        var request = ValidRequest() with { Email = email };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["email"], errors.Keys);
    }

    [Theory]
    [InlineData(200, false)]
    [InlineData(201, true)]
    public void Validate_NameLength_EnforcesColumnLimit(int length, bool hasError)
    {
        // Arrange
        var request = ValidRequest() with { Name = new string('a', length) };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(hasError, errors.ContainsKey("name"));
    }

    [Theory]
    [InlineData(254, false)]
    [InlineData(255, true)]
    public void Validate_EmailLength_EnforcesColumnLimit(int length, bool hasError)
    {
        // Arrange
        var email = new string('a', length - "@b.com".Length) + "@b.com";
        var request = ValidRequest() with { Email = email };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(hasError, errors.ContainsKey("email"));
    }

    [Theory]
    [InlineData("9999999999999999.99", false)]
    [InlineData("10000000000000000", true)]
    public void Validate_MonthlyIncomeMagnitude_EnforcesColumnLimit(string income, bool hasError)
    {
        // Arrange
        var request = ValidRequest() with { MonthlyIncome = decimal.Parse(income, System.Globalization.CultureInfo.InvariantCulture) };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(hasError, errors.ContainsKey("monthlyIncome"));
    }

    [Fact]
    public void Validate_MissingBirthDate_ReturnsBirthDateError()
    {
        // Arrange
        var request = ValidRequest() with { BirthDate = null };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["birthDate"], errors.Keys);
    }

    [Fact]
    public void Validate_MissingMonthlyIncome_ReturnsMonthlyIncomeError()
    {
        // Arrange
        var request = ValidRequest() with { MonthlyIncome = null };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["monthlyIncome"], errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_BlankPassword_ReturnsPasswordError(string? password)
    {
        // Arrange
        var request = ValidRequest() with { Password = password };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["password"], errors.Keys);
    }

    [Fact]
    public void Validate_UnderageBirthDateAndNegativeIncome_ReturnsNoErrors()
    {
        // Arrange: age and income sign belong to the domain
        var request = ValidRequest() with { BirthDate = new DateOnly(2020, 1, 1), MonthlyIncome = -1m };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_AllFieldsMissing_ReportsEveryField()
    {
        // Arrange
        var request = new RegisterCustomerRequest(null, null, null, null, null, null);

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equivalent(new[] { "name", "cpf", "email", "birthDate", "monthlyIncome", "password" }, errors.Keys);
    }

    [Fact]
    public void Validate_SeveralInvalidFields_ReportsAllAtOnce()
    {
        // Arrange
        var request = ValidRequest() with { Name = " ", Cpf = "123", Email = "a@" };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equivalent(new[] { "name", "cpf", "email" }, errors.Keys);
    }

    // Decimals cannot be attribute arguments, so the values come in as invariant-culture strings.
    [Theory]
    [InlineData("5000.555")]
    [InlineData("0.001")]
    [InlineData("9999999999999999.995")]
    public void Validate_IncomeWithMoreThanTwoDecimalPlaces_ReturnsMonthlyIncomeError(string income)
    {
        // Arrange
        var request = ValidRequest() with { MonthlyIncome = decimal.Parse(income, System.Globalization.CultureInfo.InvariantCulture) };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Equal(["monthlyIncome"], errors.Keys);
    }

    [Theory]
    [InlineData("5000")]
    [InlineData("5000.5")]
    [InlineData("5000.55")]
    [InlineData("5000.550")]
    public void Validate_IncomeWithAtMostTwoSignificantDecimalPlaces_ReturnsNoErrors(string income)
    {
        // Arrange
        var request = ValidRequest() with { MonthlyIncome = decimal.Parse(income, System.Globalization.CultureInfo.InvariantCulture) };

        // Act
        var errors = RegisterCustomerValidator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }
}

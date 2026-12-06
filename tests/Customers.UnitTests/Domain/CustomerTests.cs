using Customers.Api.Domain;

using Microsoft.Extensions.Time.Testing;

namespace Customers.UnitTests.Domain;

public class CustomerTests
{
    private static readonly DateOnly Today = new(2026, 6, 15);
    private const string ValidHash = "hashed-password";

    private static FakeTimeProvider ClockAt(DateOnly date) =>
        new(new DateTimeOffset(date.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero));

    private static Cpf ValidCpf()
    {
        var ok = Cpf.TryCreate("529.982.247-25", out var cpf);
        Assert.True(ok);
        return cpf!;
    }

    private static Result<Customer> Create(
        string? name = "Maria Silva",
        string? email = "maria@example.com",
        DateOnly? birthDate = null,
        decimal income = 1000m,
        string? passwordHash = ValidHash,
        DateOnly? today = null) =>
        Customer.Create(name, ValidCpf(), email, birthDate ?? new DateOnly(1990, 1, 1), income, passwordHash,
            ClockAt(today ?? Today));

    [Fact]
    public void Create_ValidData_SucceedsAndSetsAllProperties()
    {
        // Arrange
        var cpf = ValidCpf();
        var birth = new DateOnly(1990, 5, 20);

        // Act
        var result = Customer.Create("  Maria Silva ", cpf, "  Foo.Bar@Example.COM ", birth, 1234.56m, ValidHash,
            ClockAt(Today));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Errors);
        var c = result.Value!;
        Assert.Equal("Maria Silva", c.Name);
        Assert.Equal(cpf, c.Cpf);
        Assert.Equal("foo.bar@example.com", c.Email);
        Assert.Equal(birth, c.BirthDate);
        Assert.Equal(1234.56m, c.MonthlyIncome);
        Assert.Equal(ValidHash, c.PasswordHash);
    }

    [Fact]
    public void Create_ValidData_IdIsVersion7()
    {
        // Arrange
        // Act
        var result = Create();

        // Assert
        Assert.Equal(7, result.Value!.Id.Version);
    }

    [Fact]
    public void Create_CalledTwice_GeneratesDifferentIds()
    {
        // Arrange
        // Act
        var first = Create();
        var second = Create();

        // Assert
        Assert.NotEqual(first.Value!.Id, second.Value!.Id);
    }

    [Theory]
    [InlineData(2008, 6, 15, true)]   // turns 18 today
    [InlineData(2008, 6, 16, false)]  // turns 18 tomorrow
    [InlineData(2008, 6, 14, true)]   // turned 18 yesterday
    [InlineData(2008, 7, 10, false)]  // birthday next month: still 17
    [InlineData(2008, 7, 1, false)]   // later month, earlier day: still 17
    [InlineData(2007, 12, 31, true)]  // earlier year, later month and day: 18
    [InlineData(1980, 1, 1, true)]    // clearly adult
    [InlineData(2026, 6, 15, false)]  // born today
    [InlineData(2027, 1, 1, false)]   // future birth date
    public void Create_BirthDateAroundMinimumAge_AllowsOnlyAdults(int y, int m, int d, bool allowed)
    {
        // Arrange
        var birth = new DateOnly(y, m, d);

        // Act
        var result = Create(birthDate: birth);

        // Assert
        Assert.Equal(allowed, result.IsSuccess);
        if (!allowed)
        {
            Assert.Equal([CustomerError.Underage], result.Errors);
            Assert.Null(result.Value);
        }
    }

    [Theory]
    [InlineData(2026, 2, 28, false)] // birthday not reached yet: age 17
    [InlineData(2026, 3, 1, true)]   // birthday passed: age 18
    public void Create_Feb29Birthday_UsesStandardAgeMath(int y, int m, int d, bool allowed)
    {
        // Arrange
        var birth = new DateOnly(2008, 2, 29);

        // Act
        var result = Create(birthDate: birth, today: new DateOnly(y, m, d));

        // Assert
        Assert.Equal(allowed, result.IsSuccess);
    }

    [Theory]
    [InlineData("-0.01", false)]
    [InlineData("-1000", false)]
    [InlineData("0", true)]
    [InlineData("0.01", true)]
    [InlineData("5000", true)]
    public void Create_MonthlyIncome_RejectsOnlyNegative(string income, bool allowed)
    {
        // Arrange
        var value = decimal.Parse(income, System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var result = Create(income: value);

        // Assert
        Assert.Equal(allowed, result.IsSuccess);
        if (!allowed)
        {
            Assert.Equal([CustomerError.NegativeIncome], result.Errors);
        }
    }

    [Fact]
    public void Create_MixedCaseEmailWithSpaces_NormalizesToTrimmedLowercase()
    {
        // Arrange
        // Act
        var result = Create(email: "  Foo.Bar@Example.COM ");

        // Assert
        Assert.Equal("foo.bar@example.com", result.Value!.Email);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingEmail_ReturnsEmailRequired(string? email)
    {
        // Arrange
        // Act
        var result = Create(email: email);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.Equal([CustomerError.EmailRequired], result.Errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_ReturnsNameRequired(string? name)
    {
        // Arrange
        // Act
        var result = Create(name: name);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.Equal([CustomerError.NameRequired], result.Errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingPasswordHash_ReturnsPasswordHashRequired(string? hash)
    {
        // Arrange
        // Act
        var result = Create(passwordHash: hash);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.Equal([CustomerError.PasswordHashRequired], result.Errors);
    }

    [Fact]
    public void Create_SeveralBrokenRules_CollectsAllErrors()
    {
        // Arrange
        // Act
        var result = Create(name: " ", email: null, birthDate: new DateOnly(2020, 1, 1), income: -1m,
            passwordHash: null);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.Equal(5, result.Errors.Count);
        Assert.Contains(CustomerError.NameRequired, result.Errors);
        Assert.Contains(CustomerError.EmailRequired, result.Errors);
        Assert.Contains(CustomerError.Underage, result.Errors);
        Assert.Contains(CustomerError.NegativeIncome, result.Errors);
        Assert.Contains(CustomerError.PasswordHashRequired, result.Errors);
    }
}

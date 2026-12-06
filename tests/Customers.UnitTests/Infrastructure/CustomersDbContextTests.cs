using Customers.Api.Domain;
using Customers.Api.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Customers.UnitTests.Infrastructure;

public class CustomersDbContextTests
{
    private static IEntityType BuildCustomerEntity()
    {
        var options = new DbContextOptionsBuilder<CustomersDbContext>().UseSqlServer("Server=unused").Options;
        var context = new CustomersDbContext(options);
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Customer))!;
    }

    [Fact]
    public void Model_Customer_MapsToCustomersTable()
    {
        // Arrange
        var entity = BuildCustomerEntity();

        // Act
        var table = entity.GetTableName();

        // Assert
        Assert.Equal("Customers", table);
    }

    [Fact]
    public void Model_Id_IsKeyWithValueGeneratedNever()
    {
        // Arrange
        var entity = BuildCustomerEntity();

        // Act
        var key = entity.FindPrimaryKey();
        var id = entity.FindProperty(nameof(Customer.Id))!;

        // Assert
        Assert.NotNull(key);
        Assert.Equal([id], key.Properties);
        Assert.Equal(ValueGenerated.Never, id.ValueGenerated);
    }

    [Theory]
    [InlineData(nameof(Customer.Cpf), "varchar(11)", 11, false)]
    [InlineData(nameof(Customer.Email), "nvarchar(254)", 254, true)]
    [InlineData(nameof(Customer.Name), "nvarchar(200)", 200, true)]
    [InlineData(nameof(Customer.PasswordHash), "nvarchar(200)", 200, true)]
    public void Model_StringColumns_HaveExpectedTypeLengthAndAreRequired(
        string property, string columnType, int maxLength, bool unicode)
    {
        // Arrange
        var entity = BuildCustomerEntity();

        // Act
        var prop = entity.FindProperty(property)!;

        // Assert
        Assert.Equal(columnType, prop.GetColumnType());
        Assert.Equal(maxLength, prop.GetMaxLength());
        Assert.Equal(unicode, prop.IsUnicode() ?? true);
        Assert.False(prop.IsNullable);
    }

    [Theory]
    [InlineData(nameof(Customer.MonthlyIncome), "decimal(18,2)")]
    [InlineData(nameof(Customer.BirthDate), "date")]
    public void Model_NumericAndDateColumns_HaveExpectedColumnType(string property, string columnType)
    {
        // Arrange
        var entity = BuildCustomerEntity();

        // Act
        var prop = entity.FindProperty(property)!;

        // Assert
        Assert.Equal(columnType, prop.GetColumnType());
    }

    [Fact]
    public void CpfConverter_ValidCpf_StoresDigitsAndRoundTrips()
    {
        // Arrange
        Assert.True(Cpf.TryCreate("529.982.247-25", out var cpf));
        var converter = BuildCustomerEntity().FindProperty(nameof(Customer.Cpf))!.GetValueConverter()!;

        // Act
        var stored = converter.ConvertToProvider(cpf);
        var restored = converter.ConvertFromProvider(stored);

        // Assert
        Assert.Equal("52998224725", stored);
        Assert.Equal(cpf, restored);
    }

    [Theory]
    [InlineData(nameof(Customer.Cpf))]
    [InlineData(nameof(Customer.Email))]
    public void Model_CpfAndEmail_HaveSeparateUniqueIndexes(string property)
    {
        // Arrange
        var entity = BuildCustomerEntity();

        // Act
        var indexes = entity.GetIndexes()
            .Where(i => i.Properties.Select(p => p.Name).SequenceEqual([property]))
            .ToList();

        // Assert
        var index = Assert.Single(indexes);
        Assert.True(index.IsUnique);
    }
}

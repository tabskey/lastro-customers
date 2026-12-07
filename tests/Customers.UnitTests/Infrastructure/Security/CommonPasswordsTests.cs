using Customers.Api.Infrastructure.Security;

namespace Customers.UnitTests.Infrastructure.Security;

public class CommonPasswordsTests
{
    [Theory]
    [InlineData("123456789123456789")]
    [InlineData("qazwsxedcrfvtgb")]
    [InlineData("QAZWSXEDCRFVTGB")]
    [InlineData("1qaz2wsx3edc4rfv")]
    public void Contains_ListedPasswordInAnyCase_ReturnsTrue(string password)
    {
        // Arrange

        // Act
        var found = CommonPasswords.Contains(password);

        // Assert
        Assert.True(found);
    }

    [Theory]
    [InlineData("correct horse battery staple")]
    [InlineData("S3cr3t-Pa55-xyz")]
    public void Contains_UnlistedPassword_ReturnsFalse(string password)
    {
        // Arrange

        // Act
        var found = CommonPasswords.Contains(password);

        // Assert
        Assert.False(found);
    }

    // The set is private, so its size is checked through the source file: every line must be found, and there must be 10,000+.
    [Fact]
    public void Contains_EveryLineOfTheSourceList_ReturnsTrueAndListHasAtLeast10000Entries()
    {
        // Arrange
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Customers.Api"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var lines = File.ReadAllLines(Path.Combine(
            dir.FullName, "src", "Customers.Api", "Infrastructure", "Security", "common-passwords.txt"))
            .Where(l => l.Length > 0).ToList();

        // Act
        var missing = lines.Where(l => !CommonPasswords.Contains(l)).ToList();

        // Assert
        Assert.True(lines.Count >= 10_000);
        Assert.Empty(missing);
    }
}

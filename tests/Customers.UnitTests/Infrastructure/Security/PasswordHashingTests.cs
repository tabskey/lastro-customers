using Customers.Api.Domain;
using Customers.Api.Infrastructure.Security;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Customers.UnitTests.Infrastructure.Security;

public class PasswordHashingTests
{
    [Fact]
    public void IterationCount_Constant_Is210000()
    {
        // Arrange

        // Act
        var count = PasswordHashing.IterationCount;

        // Assert
        Assert.Equal(210_000, count);
    }

    [Fact]
    public void VerifyHashedPassword_HasherWithConfiguredIterations_AcceptsSamePasswordOnly()
    {
        // Arrange
        var hasher = new PasswordHasher<Customer>(
            Options.Create(new PasswordHasherOptions { IterationCount = PasswordHashing.IterationCount }));
        var hash = hasher.HashPassword(null!, "correct horse battery staple");

        // Act
        var same = hasher.VerifyHashedPassword(null!, hash, "correct horse battery staple");
        var other = hasher.VerifyHashedPassword(null!, hash, "another password entirely");

        // Assert
        Assert.Equal(PasswordVerificationResult.Success, same);
        Assert.Equal(PasswordVerificationResult.Failed, other);
    }
}

using Customers.Api.Features.RegisterCustomer;

namespace Customers.UnitTests.Features.RegisterCustomer;

public class RegisterCustomerRequestTests
{
    [Fact]
    public void ToString_Request_ReturnsRedactedConstant()
    {
        // Arrange
        var request = new RegisterCustomerRequest(
            "Maria Silva", "52998224725", "maria@example.com", new DateOnly(1990, 1, 1), 1000m, "S3cr3t-Pa55-xyz");

        // Act
        var text = request.ToString();

        // Assert
        Assert.Equal("RegisterCustomerRequest { redacted }", text);
        Assert.DoesNotContain("S3cr3t-Pa55-xyz", text);
        Assert.DoesNotContain("52998224725", text);
        Assert.DoesNotContain("maria@example.com", text);
    }
}

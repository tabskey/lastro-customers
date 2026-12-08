using Customers.Api.Domain;
using Customers.Api.Infrastructure.Security;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Customers.Api.Features.Auth.Login;

public class LoginHandler(
    ICustomerRepository customers,
    IRefreshTokenRepository refreshTokens,
    IPasswordHasher<Customer> hasher,
    DummyPasswordHash dummyHash,
    JwtTokenIssuer issuer,
    IRefreshTokenGenerator generator,
    IOptions<JwtOptions> jwt,
    TimeProvider time,
    ILogger<LoginHandler> logger)
{
    public async Task<LoginResult> HandleAsync(LoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
            return Fail();

        var customer = await customers.GetByEmailAsync(request.Email.Trim().ToLowerInvariant(), ct);
        // Passwords are never trimmed.
        var password = PasswordHashing.Normalize(request.Password);

        var verdict = hasher.VerifyHashedPassword(customer!, customer?.PasswordHash ?? dummyHash.Value, password);
        if (customer is null || verdict == PasswordVerificationResult.Failed)
            return Fail();

        var options = jwt.Value;
        var raw = generator.NewToken();
        var token = RefreshToken.Issue(customer.Id, Guid.CreateVersion7(), RefreshTokenHashing.Hash(raw), time,
            TimeSpan.FromHours(options.RefreshTokenLifetimeHours));
        await refreshTokens.AddAsync(token, ct);

        logger.LogInformation("Login succeeded for customer {CustomerId}", customer.Id);
        return new LoginResult.Success(issuer.Issue(customer.Id, customer.Name), options.LifetimeMinutes * 60, raw,
            token.ExpiresAt);
    }

    private LoginResult Fail()
    {
        logger.LogWarning("Login failed");
        return new LoginResult.Unauthorized();
    }
}

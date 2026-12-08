using System.Text;

namespace Customers.Api.Infrastructure.Security;

public static class PasswordHashing
{
    // OWASP minimum for PBKDF2-HMAC-SHA512, which is what PasswordHasher uses by default in .NET 7+.
    public const int IterationCount = 210_000;

    // NFC, as NIST SP 800-63B rev. 4 requires; the register validator and handler (and the T-203 login) must all use it.
    public static string Normalize(string password) => password.Normalize(NormalizationForm.FormC);
}

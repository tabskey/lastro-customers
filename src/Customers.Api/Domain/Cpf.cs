using System.Diagnostics.CodeAnalysis;

namespace Customers.Api.Domain;

public sealed record Cpf
{
    private const string Mask = "000.000.000-00";

    private Cpf(string digits) => Digits = digits;

    public string Digits { get; }

    // Computed (no backing field), so record equality depends on Digits only.
    public string Masked => "***.***.***-" + Digits[9..];

    public static bool TryCreate(string? value, [NotNullWhen(true)] out Cpf? cpf)
    {
        cpf = null;

        if (value is not { Length: 11 or 14 })
        {
            return false;
        }

        Span<int> digits = stackalloc int[11];
        var count = 0;

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];

            if (value.Length == 14 && Mask[i] != '0')
            {
                if (c != Mask[i])
                {
                    return false;
                }

                continue;
            }

            if (!char.IsAsciiDigit(c))
            {
                return false;
            }

            digits[count++] = c - '0';
        }

        var allSame = true;
        for (var i = 1; i < 11; i++)
        {
            allSame &= digits[i] == digits[0];
        }

        if (allSame || CheckDigit(digits, 9) != digits[9] || CheckDigit(digits, 10) != digits[10])
        {
            return false;
        }

        cpf = new Cpf(string.Create(11, digits.ToArray(), (span, d) =>
        {
            for (var i = 0; i < 11; i++)
            {
                span[i] = (char)('0' + d[i]);
            }
        }));
        return true;
    }

    public override string ToString() => Masked;

    private static int CheckDigit(ReadOnlySpan<int> digits, int length)
    {
        var sum = 0;
        for (var i = 0; i < length; i++)
        {
            sum += digits[i] * (length + 1 - i);
        }

        var remainder = sum % 11;
        return remainder < 2 ? 0 : 11 - remainder;
    }
}

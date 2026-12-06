namespace Customers.Api.Domain;

public static class Cpf
{
    private const string Mask = "000.000.000-00";

    public static bool IsValid(string? value)
    {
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

        return !allSame
            && CheckDigit(digits, 9) == digits[9]
            && CheckDigit(digits, 10) == digits[10];
    }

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

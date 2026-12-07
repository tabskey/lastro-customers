using System.Text.RegularExpressions;

using Customers.Api.Domain;

using Serilog.Events;
using Serilog.Formatting;

namespace Customers.Api.Infrastructure.Logging;

public sealed class CpfMaskingFormatter(ITextFormatter inner) : ITextFormatter
{
    // A JSON escape (\n \r \t \f \b or \uXXXX) right before the digits counts as a boundary (compact JSON escapes control chars).
    // A timeout throws, so Serilog drops the line; it is never written unmasked.
    private static readonly Regex CpfCandidate = new(
        @"(?:(?<![\p{L}\p{N}])|(?<=\\[nrtfb])|(?<=\\u[0-9A-Fa-f]{4}))(?:[0-9]{3}\.[0-9]{3}\.[0-9]{3}-[0-9]{2}|[0-9]{11})(?![\p{L}\p{N}])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    public void Format(LogEvent logEvent, TextWriter output)
    {
        var buffer = new StringWriter();
        inner.Format(logEvent, buffer);

        // Only checksum-valid CPFs are masked, to avoid hiding other numbers.
        output.Write(CpfCandidate.Replace(
            buffer.ToString(), m => Cpf.TryCreate(m.Value, out var cpf) ? cpf.Masked : m.Value));
    }
}

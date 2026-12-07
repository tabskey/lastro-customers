using System.Diagnostics.CodeAnalysis;

using Customers.Api.Domain;

using Serilog.Core;
using Serilog.Events;

namespace Customers.Api.Infrastructure.Logging;

public sealed class CpfDestructuringPolicy : IDestructuringPolicy
{
    public bool TryDestructure(
        object value, ILogEventPropertyValueFactory propertyValueFactory, [NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        if (value is Cpf cpf)
        {
            result = new ScalarValue(cpf.Masked);
            return true;
        }

        result = null;
        return false;
    }
}

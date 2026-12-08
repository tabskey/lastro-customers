using System.Diagnostics.CodeAnalysis;

using Customers.Api.Domain;
using Customers.Api.Features.RegisterCustomer;

using Serilog.Core;
using Serilog.Events;

namespace Customers.Api.Infrastructure.Logging;

// Safety net only: the rule is "log identifiers, never entities".
public sealed class SensitiveDataDestructuringPolicy : IDestructuringPolicy
{
    public bool TryDestructure(
        object value, ILogEventPropertyValueFactory propertyValueFactory, [NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        switch (value)
        {
            case Customer customer:
                result = new StructureValue([new LogEventProperty("Id", new ScalarValue(customer.Id))]);
                return true;
            case RegisterCustomerRequest:
                result = new ScalarValue("[redacted]");
                return true;
            default:
                result = null;
                return false;
        }
    }
}

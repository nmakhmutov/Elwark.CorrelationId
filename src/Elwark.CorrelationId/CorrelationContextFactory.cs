using Elwark.CorrelationId.Abstractions;

namespace Elwark.CorrelationId;

internal sealed class CorrelationContextFactory(ICorrelationContextAccessor accessor) : ICorrelationContextFactory
{
    public CorrelationContext Create(string correlationId, string header) =>
        accessor.CorrelationContext = new CorrelationContext(correlationId, header);

    public void Dispose() =>
        accessor.CorrelationContext = null;
}

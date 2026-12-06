using Elwark.CorrelationId.Abstractions;

namespace Elwark.CorrelationId.Http;

internal sealed class CorrelationIdHandler(ICorrelationContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (accessor.CorrelationContext is not { } context)
            return base.SendAsync(request, ct);

        if (!request.Headers.Contains(context.Header))
            request.Headers.Add(context.Header, context.CorrelationId);

        return base.SendAsync(request, ct);
    }
}

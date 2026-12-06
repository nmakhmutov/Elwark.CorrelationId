using Elwark.CorrelationId.Abstractions;
using Microsoft.AspNetCore.Http;

namespace Elwark.CorrelationId.Http.Providers;

internal sealed class TraceIdentifierCorrelationIdProvider(IHttpContextAccessor httpContextAccessor) 
    : ICorrelationIdProvider
{
    public string GenerateCorrelationId() =>
        httpContextAccessor.HttpContext?.TraceIdentifier
        ?? throw new InvalidOperationException("No active HttpContext is available.");
}

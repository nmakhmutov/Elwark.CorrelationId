using Elwark.CorrelationId.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Elwark.CorrelationId.DependencyInjection;

internal sealed class CorrelationIdBuilder(IServiceCollection services) : ICorrelationIdBuilder
{
    public IServiceCollection Services { get; } = services;
}

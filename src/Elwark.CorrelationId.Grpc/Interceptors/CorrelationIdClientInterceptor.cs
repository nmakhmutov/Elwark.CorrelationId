using Elwark.CorrelationId.Abstractions;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.Extensions.Options;

namespace Elwark.CorrelationId.Grpc.Interceptors;

internal sealed class CorrelationIdClientInterceptor : Interceptor
{
    private readonly ICorrelationContextAccessor _accessor;
    private readonly CorrelationIdOptions _options;

    public CorrelationIdClientInterceptor(ICorrelationContextAccessor accessor, IOptions<CorrelationIdOptions> options)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        ArgumentNullException.ThrowIfNull(options);

        _accessor = accessor;
        _options = options.Value;
    }

    public override TResponse BlockingUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        BlockingUnaryCallContinuation<TRequest, TResponse> continuation) =>
        base.BlockingUnaryCall(request, WithCorrelationId(context), continuation);

    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation) =>
        base.AsyncUnaryCall(request, WithCorrelationId(context), continuation);

    public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncServerStreamingCallContinuation<TRequest, TResponse> continuation) =>
        base.AsyncServerStreamingCall(request, WithCorrelationId(context), continuation);

    public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncClientStreamingCallContinuation<TRequest, TResponse> continuation) =>
        base.AsyncClientStreamingCall(WithCorrelationId(context), continuation);

    public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncDuplexStreamingCallContinuation<TRequest, TResponse> continuation) =>
        base.AsyncDuplexStreamingCall(WithCorrelationId(context), continuation);

    private ClientInterceptorContext<TRequest, TResponse> WithCorrelationId<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context)
        where TRequest : class
        where TResponse : class
    {
        if (_accessor.CorrelationContext is not { } correlationContext)
            return context;

        var headers = context.Options.Headers;
        if (IsCorrelationIdExists(headers))
            return context;

        var entry = new Metadata.Entry(_options.ResponseHeader, correlationContext.CorrelationId);
        if (headers is null)
            return new ClientInterceptorContext<TRequest, TResponse>(
                context.Method,
                context.Host,
                context.Options.WithHeaders([entry])
            );

        headers.Add(entry);
        return context;
    }

    private bool IsCorrelationIdExists(Metadata? metadata)
    {
        if (metadata is null)
            return false;

        var header = _options.ResponseHeader;
        return metadata.Any(entry => string.Equals(entry.Key, header, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(entry.Value));
    }
}

using System.Diagnostics.CodeAnalysis;
using Elwark.CorrelationId.Abstractions;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Elwark.CorrelationId.Grpc.Interceptors;

internal sealed class CorrelationIdServerInterceptor : Interceptor
{
    private readonly ICorrelationContextFactory _factory;
    private readonly ILogger<CorrelationIdServerInterceptor> _logger;
    private readonly CorrelationIdOptions _options;
    private readonly ICorrelationIdProvider _provider;

    public CorrelationIdServerInterceptor(ICorrelationIdProvider provider,
        ILogger<CorrelationIdServerInterceptor> logger, IOptions<CorrelationIdOptions> options,
        ICorrelationContextFactory factory)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(factory);

        _provider = provider;
        _logger = logger;
        _options = options.Value;
        _factory = factory;
    }

    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        var header = ResolveAndValidateHeader(context);

        using (_factory)
        {
            using var scope = await SetupCorrelationAsync(context, header).ConfigureAwait(false);
            return await continuation(request, context).ConfigureAwait(false);
        }
    }

    public override async Task<TResponse> ClientStreamingServerHandler<TRequest, TResponse>(
        IAsyncStreamReader<TRequest> requestStream,
        ServerCallContext context,
        ClientStreamingServerMethod<TRequest, TResponse> continuation)
    {
        var header = ResolveAndValidateHeader(context);

        using (_factory)
        {
            using var scope = await SetupCorrelationAsync(context, header).ConfigureAwait(false);
            return await continuation(requestStream, context).ConfigureAwait(false);
        }
    }

    public override async Task ServerStreamingServerHandler<TRequest, TResponse>(
        TRequest request,
        IServerStreamWriter<TResponse> responseStream,
        ServerCallContext context,
        ServerStreamingServerMethod<TRequest, TResponse> continuation)
    {
        var header = ResolveAndValidateHeader(context);

        using (_factory)
        {
            using var scope = await SetupCorrelationAsync(context, header).ConfigureAwait(false);
            await continuation(request, responseStream, context).ConfigureAwait(false);
        }
    }

    public override async Task DuplexStreamingServerHandler<TRequest, TResponse>(
        IAsyncStreamReader<TRequest> requestStream,
        IServerStreamWriter<TResponse> responseStream,
        ServerCallContext context,
        DuplexStreamingServerMethod<TRequest, TResponse> continuation)
    {
        var header = ResolveAndValidateHeader(context);

        using (_factory)
        {
            using var scope = await SetupCorrelationAsync(context, header).ConfigureAwait(false);
            await continuation(requestStream, responseStream, context).ConfigureAwait(false);
        }
    }

    private string? ResolveAndValidateHeader(ServerCallContext context)
    {
        string? header = null;
        var hasCorrelationId = (_options.EnforceHeader || !_options.IgnoreRequestHeader)
                               && TryGetIdFromMetadata(context.RequestHeaders, out header);

        if (_options.EnforceHeader && !hasCorrelationId)
            ThrowHeaderNotFoundException();

        return header;
    }

    private async ValueTask<IDisposable?> SetupCorrelationAsync(ServerCallContext context, string? header)
    {
        var correlation = _factory.Create(GetOrCreateId(header), _options.RequestHeader);

        if (_options.IncludeInResponse && !HasMetadataValue(context.ResponseTrailers, _options.ResponseHeader))
            await context.WriteResponseHeadersAsync([
                new Metadata.Entry(_options.ResponseHeader, correlation.CorrelationId)
            ]).ConfigureAwait(false);

        return _options.AddToLoggingScope
            ? _logger.BeginScope(new CorrelationIdLogScope(_options.LoggingScopeKey, correlation.CorrelationId))
            : null;
    }

    private bool TryGetIdFromMetadata(Metadata? metadata, [MaybeNullWhen(false)] out string header)
    {
        if (TryFindMetadataValue(metadata, _options.RequestHeader, out header))
        {
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.CorrelationIdFound(header);

            return true;
        }

        return false;
    }

    private static bool HasMetadataValue(Metadata? metadata, string key) =>
        TryFindMetadataValue(metadata, key, out _);

    private static bool TryFindMetadataValue(Metadata? metadata, string key, [MaybeNullWhen(false)] out string value)
    {
        if (metadata is not null)
        {
            foreach (var entry in metadata)
            {
                if (!string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase)
                    || string.IsNullOrEmpty(entry.Value))
                    continue;

                value = entry.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    private string GetOrCreateId(string? header)
    {
        if (_options.IgnoreRequestHeader)
            return _provider.GenerateCorrelationId();

        return string.IsNullOrEmpty(header) ? _provider.GenerateCorrelationId() : header;
    }

    [DoesNotReturn]
    private void ThrowHeaderNotFoundException()
    {
        if (_logger.IsEnabled(LogLevel.Error))
            _logger.RequestHeaderNotFound(_options.RequestHeader);

        var message = $"The '{_options.RequestHeader}' request header is required, but was not found.";
        throw new RpcException(new Status(StatusCode.InvalidArgument, message));
    }
}

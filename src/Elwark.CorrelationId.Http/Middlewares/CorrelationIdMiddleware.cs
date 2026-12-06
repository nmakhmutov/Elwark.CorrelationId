using Elwark.CorrelationId.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Elwark.CorrelationId.Http.Middlewares;

internal sealed class CorrelationIdMiddleware
{
    private readonly ILogger<CorrelationIdMiddleware> _logger;
    private readonly RequestDelegate _next;
    private readonly CorrelationIdOptions _options;
    private readonly ICorrelationIdProvider _provider;

    public CorrelationIdMiddleware(ILogger<CorrelationIdMiddleware> logger, RequestDelegate next,
        IOptions<CorrelationIdOptions> options, ICorrelationIdProvider provider)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(provider);

        _logger = logger;
        _next = next;
        _options = options.Value;
        _provider = provider;
    }

    public Task Invoke(HttpContext context, ICorrelationContextFactory factory)
    {
        StringValues header = default;
        var hasCorrelationId = (_options.EnforceHeader || !_options.IgnoreRequestHeader)
            && TryGetIdFromHeader(context, out header);

        if (_options.EnforceHeader && !hasCorrelationId)
            return WriteHeaderNotFoundError(context);

        return InvokeCoreAsync(context, factory, header);
    }

    private async Task InvokeCoreAsync(HttpContext context, ICorrelationContextFactory factory, StringValues header)
    {
        using (factory)
        {
            var correlation = factory.Create(GetOrCreateId(header), _options.RequestHeader);

            if (_options.UpdateTraceIdentifier)
                context.TraceIdentifier = correlation.CorrelationId;

            // apply the correlation ID to the response header for client side tracking
            if (_options.IncludeInResponse)
                context.Response.OnStarting(
                    static state =>
                    {
                        var (response, responseHeader, correlationId) = ((HttpResponse, string, string))state;
                        if (!response.Headers.ContainsKey(responseHeader))
                            response.Headers.Append(responseHeader, correlationId);

                        return Task.CompletedTask;
                    },
                    (context.Response, _options.ResponseHeader, correlation.CorrelationId)
                );

            if (!_options.AddToLoggingScope)
            {
                await _next(context).ConfigureAwait(false);
                return;
            }

            using (_logger.BeginScope(new CorrelationIdLogScope(_options.LoggingScopeKey, correlation.CorrelationId)))
                await _next(context).ConfigureAwait(false);
        }
    }

    private bool TryGetIdFromHeader(HttpContext context, out StringValues header) =>
        context.Request.Headers.TryGetValue(_options.RequestHeader, out header) && !StringValues.IsNullOrEmpty(header);

    private string GetOrCreateId(StringValues header)
    {
        if (_options.IgnoreRequestHeader)
            return _provider.GenerateCorrelationId();

        return header.Count > 0 && !string.IsNullOrEmpty(header[0])
            ? header[0]!
            : _provider.GenerateCorrelationId();
    }

    private Task WriteHeaderNotFoundError(HttpContext context)
    {
        if (_logger.IsEnabled(LogLevel.Error))
            _logger.RequestHeaderNotFound(_options.RequestHeader);

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return context.Response
            .WriteAsync($"The '{_options.RequestHeader}' request header is required, but was not found.");
    }
}

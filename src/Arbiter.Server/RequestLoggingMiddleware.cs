using System.Diagnostics;
using System.Text;

using Arbiter.Services;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Arbiter.Server;

/// <summary>
/// Middleware that logs HTTP request/response metadata (method, path, status code, and elapsed time),
/// with optional request-body logging based on configured MIME types and size limits, and enriched user
/// claim scope/activity context for correlated diagnostics.
/// </summary>
public partial class RequestLoggingMiddleware
{
    // Optimal buffer size for most request bodies
    private const int DefaultBufferSize = 1024;

    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;
    private readonly RequestLoggingOptions _options;
    private readonly ReadOnlyMemory<char>[] _allowedMimeTypes;
    private readonly List<GlobMatcher> _ignorePathMatchers;

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestLoggingMiddleware"/> class.
    /// </summary>
    /// <param name="next">The next middleware in the pipeline.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="options">The request logging configuration options.</param>
    public RequestLoggingMiddleware(
        RequestDelegate next,
        ILogger<RequestLoggingMiddleware> logger,
        IOptions<RequestLoggingOptions> options)
    {
        _next = next;
        _logger = logger;
        _options = options.Value;

        // Pre-process MIME types into ReadOnlyMemory<char> for zero-allocation span comparisons
        _allowedMimeTypes = [.. _options.RequestBodyMimeTypes.Select(static t => t.AsMemory())];

        // Pre-process ignore paths into GlobMatchers for efficient matching
        _ignorePathMatchers = [.. _options.IgnorePaths?.Select(path => new GlobMatcher(path)) ?? []];
    }

    /// <summary>
    /// Invokes the middleware to process an HTTP request.
    /// </summary>
    /// <param name="context">The HTTP context for the current request.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        var requestPath = context.Request.Path.Value;
        if (_ignorePathMatchers.Exists(m => m.IsMatch(requestPath)))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        // start timing
        var timestamp = Stopwatch.GetTimestamp();

        // capture request details
        var requestMethod = context.Request.Method;

        // buffer the request body if configured; it is read after the response status is known
        var bodyStream = BufferBody(context.Request);

        Exception? exception = null;

        try
        {
            await _next(context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // the exception is handled further up the pipeline; keep it so the request is logged as failed
            exception = ex;
            throw;
        }
        finally
        {
            // capture response details
            var statusCode = ComputeStatusCode(context, exception);

            // determine log level based on status code
            LogLevel logLevel = ComputeLevel(statusCode);

            // calculate elapsed time
            var elapsed = Stopwatch.GetElapsedTime(timestamp);

            // read the buffered request body only when it will be written
            string? requestBody = null;
            if (bodyStream is not null && ShouldIncludeBody(statusCode, exception is not null) && _logger.IsEnabled(logLevel))
            {
                requestBody = await ReadBody(bodyStream, context.RequestAborted).ConfigureAwait(false);
                requestBody = RedactBody(context, requestBody);
            }

            // Create the claim-based scope here (in finally) so we capture the final authenticated user state
            // after downstream middleware/endpoint execution. Creating it before _next could capture an early
            // principal that is later changed/augmented by authentication or endpoint-specific logic.
            // We only need this scope for the terminal request log entry emitted below.
            using var scope = ClaimLoggingContext.BeginScope(_logger, context.User, _options);

            if (string.IsNullOrEmpty(requestBody))
                LogRequestBasic(_logger, logLevel, requestMethod, requestPath, statusCode, elapsed.TotalMilliseconds);
            else
                LogRequestBody(_logger, logLevel, requestMethod, requestPath, statusCode, elapsed.TotalMilliseconds, requestBody);
        }
    }

    /// <summary>
    /// Computes the status code to log, accounting for an exception that escaped the downstream pipeline.
    /// </summary>
    /// <param name="context">The HTTP context for the current request.</param>
    /// <param name="exception">The exception that escaped the downstream pipeline, if any.</param>
    /// <returns>The status code the client receives.</returns>
    /// <remarks>
    /// When an exception escapes before the response has started, the exception handler upstream writes the response,
    /// so the status code is resolved the way <see cref="ProblemDetailsExtensions"/> maps the exception: 400 for a
    /// validation exception, the status code stored in its <see cref="Exception.Data"/>, otherwise 500.
    /// </remarks>
    private static int ComputeStatusCode(HttpContext context, Exception? exception)
    {
        // once the response has started, its status code is what the client received
        if (exception is null || context.Response.HasStarted)
            return context.Response.StatusCode;

        if (context.RequestAborted.IsCancellationRequested)
            return StatusCodes.Status499ClientClosedRequest;

        // the response status is still the default; the exception will be turned into an error response upstream
        return ProblemDetailsExtensions.GetStatusCode(exception) ?? StatusCodes.Status500InternalServerError;
    }

    /// <summary>
    /// Computes the appropriate log level based on the HTTP status code.
    /// </summary>
    /// <param name="statusCode">The HTTP status code to evaluate.</param>
    /// <returns>The corresponding <see cref="LogLevel"/> for the status code.</returns>
    private LogLevel ComputeLevel(int statusCode)
    {
        if (statusCode >= StatusCodes.Status500InternalServerError)
            return LogLevel.Error;

        if (statusCode == StatusCodes.Status404NotFound)
            return LogLevel.Debug;

        if (statusCode >= StatusCodes.Status400BadRequest)
            return LogLevel.Warning;

        return _options.LogLevel;
    }

    /// <summary>
    /// Determines whether the request body should be logged based on configuration settings.
    /// </summary>
    /// <param name="request">The HTTP request to evaluate.</param>
    /// <returns><c>true</c> if the request body should be logged; otherwise, <c>false</c>.</returns>
    private bool ShouldLogBody(HttpRequest request)
    {
        if (_options.IncludeRequestBody is not (RequestBodyLogging.Always or RequestBodyLogging.OnError))
            return false;

        if (request.ContentLength is null or 0)
            return false;

        if (request.ContentLength > _options.RequestBodyMaxSize)
            return false;

        if (string.IsNullOrEmpty(request.ContentType))
            return false;

        // Extract media type without allocating new strings
        var contentType = request.ContentType.AsSpan();
        var semicolonIndex = contentType.IndexOf(';');
        if (semicolonIndex >= 0)
            contentType = contentType[..semicolonIndex];

        contentType = contentType.Trim();

        // Check against pre-processed MIME types with zero allocation
        foreach (var allowedType in _allowedMimeTypes)
        {
            if (contentType.Equals(allowedType.Span, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Determines whether the buffered request body should be included for a completed request.
    /// </summary>
    /// <param name="statusCode">The response status code.</param>
    /// <param name="failed">Whether an exception escaped the downstream pipeline.</param>
    /// <returns><see langword="true"/> if the request body should be included; otherwise, <see langword="false"/>.</returns>
    private bool ShouldIncludeBody(int statusCode, bool failed)
        => _options.IncludeRequestBody switch
        {
            RequestBodyLogging.Always => true,
            RequestBodyLogging.OnError => failed || statusCode >= StatusCodes.Status400BadRequest,
            _ => false,
        };

    /// <summary>
    /// Enables buffering of the request body so it can be read for logging after the request completes.
    /// </summary>
    /// <param name="request">The HTTP request whose body to buffer.</param>
    /// <returns>
    /// The seekable request body stream, or <see langword="null"/> if the body should not be logged or buffering fails.
    /// </returns>
    /// <remarks>
    /// The buffered stream is captured so a body stream replaced further down the pipeline is not read instead.
    /// </remarks>
    private Stream? BufferBody(HttpRequest request)
    {
        if (!ShouldLogBody(request))
            return null;

        try
        {
            // keep the bytes downstream reads so the body can be replayed after the request completes
            request.EnableBuffering();

            return request.Body;
        }
        catch
        {
            // ignore any errors buffering the body for logging
            return null;
        }
    }

    /// <summary>
    /// Reads the buffered request body as a string for logging purposes.
    /// </summary>
    /// <param name="body">The seekable request body stream returned by <see cref="BufferBody"/>.</param>
    /// <param name="cancellationToken">The token to cancel the read when the request is aborted.</param>
    /// <returns>
    /// A <see cref="ValueTask{TResult}"/> containing the request body as a string, or <see langword="null"/> if an error occurs.
    /// </returns>
    /// <remarks>
    /// Rewinding replays the bytes downstream already read from the buffer, then reads any part of the body it left
    /// unread. Any errors during reading, such as the body being disposed downstream, are ignored and return <see langword="null"/>.
    /// </remarks>
    private static async ValueTask<string?> ReadBody(Stream body, CancellationToken cancellationToken)
    {
        try
        {
            body.Position = 0;

            using var reader = new StreamReader(
                body,
                encoding: Encoding.UTF8,
                detectEncodingFromByteOrderMarks: false,
                bufferSize: DefaultBufferSize,
                leaveOpen: true);

            return await reader
                .ReadToEndAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            // ignore any errors reading the body for logging
            return null;
        }
    }

    /// <summary>
    /// Redacts the request body with the configured <see cref="RequestLoggingOptions.RequestBodyRedactor"/>.
    /// </summary>
    /// <param name="context">The HTTP context for the current request.</param>
    /// <param name="body">The request body read for logging.</param>
    /// <returns>
    /// The redacted request body, the body unchanged when no redactor is configured, or <see langword="null"/>
    /// when the redactor returns <see langword="null"/> or throws.
    /// </returns>
    private string? RedactBody(HttpContext context, string? body)
    {
        var redactor = _options.RequestBodyRedactor;
        if (redactor is null || string.IsNullOrEmpty(body))
            return body;

        try
        {
            return redactor(context, body);
        }
        catch (Exception ex)
        {
            // never log a body that could not be redacted
            LogRedactionFailed(_logger, ex);
            return null;
        }
    }

    [LoggerMessage(EventId = 1, Message = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms")]
    private static partial void LogRequestBasic(ILogger logger, LogLevel logLevel, string? requestMethod, string? requestPath, int statusCode, double elapsed);

    [LoggerMessage(EventId = 2, Message = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms;\n{RequestBody}")]
    private static partial void LogRequestBody(ILogger logger, LogLevel logLevel, string? requestMethod, string? requestPath, int statusCode, double elapsed, string? requestBody);

    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "Request body redaction failed; the request is logged without its body")]
    private static partial void LogRedactionFailed(ILogger logger, Exception exception);
}

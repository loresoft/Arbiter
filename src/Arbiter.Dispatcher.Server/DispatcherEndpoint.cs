using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net.Mime;
using System.Security.Claims;
using System.Text.Json;

using Arbiter.CommandQuery;
using Arbiter.CommandQuery.Definitions;
using Arbiter.CommandQuery.Extensions;
using Arbiter.CommandQuery.Options;
using Arbiter.Mediation;

using MessagePack;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using ProblemDetails = Arbiter.CommandQuery.Models.ProblemDetails;

namespace Arbiter.Dispatcher.Server;

/// <summary>
/// Provides an HTTP endpoint for dispatching mediator commands and queries.
/// </summary>
public partial class DispatcherEndpoint
{
    private readonly ILogger<DispatcherEndpoint> _logger;
    private readonly string? _serverVersion;
    private readonly DispatcherAuthorization _authorization = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="DispatcherEndpoint"/> class.
    /// </summary>
    /// <param name="logger">The logger instance for diagnostic logging.</param>
    /// <param name="environmentOptions">
    /// The environment options that supply <see cref="EnvironmentOptions.ApplicationVersion"/>, returned to clients in the
    /// <see cref="DispatcherConstants.ServerVersionHeader"/> header.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="logger"/> or <paramref name="environmentOptions"/> is <see langword="null"/>.</exception>
    public DispatcherEndpoint(ILogger<DispatcherEndpoint> logger, IOptions<EnvironmentOptions> environmentOptions)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(environmentOptions);

        _logger = logger;

        // a version that is not a valid header value would fail every response, so it is not sent
        var serverVersion = environmentOptions.Value.ApplicationVersion;

        if (DispatcherConstants.IsValidVersion(serverVersion))
            _serverVersion = serverVersion;
        else if (!string.IsNullOrEmpty(serverVersion))
            LogInvalidServerVersion(_logger, DispatcherConstants.ServerVersionHeader);
    }

    /// <summary>
    /// Adds the dispatcher endpoint route to the application's endpoint route builder.
    /// The endpoint supports both JSON (application/json) and MessagePack (application/x-msgpack) content types.
    /// Defaults to JSON when no Content-Type header is specified.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder to add the route to.</param>
    /// <returns>An <see cref="IEndpointConventionBuilder"/> that can be used to further customize the endpoint.</returns>
    /// <remarks>
    /// The endpoint authorizes each request by its request type, so the authorization middleware only authenticates the
    /// user. The authorization configured on the route, such as <c>RequireAuthorization()</c>, applies to every request type
    /// except types annotated with an <see cref="IAllowAnonymous"/> attribute, such as <see cref="AllowAnonymousAttribute"/>.
    /// Request types annotated with an <see cref="IAuthorizeData"/> attribute, such as <see cref="AuthorizeAttribute"/>, add
    /// their requirements to the route authorization.
    /// </remarks>
    public IEndpointConventionBuilder AddRoute(IEndpointRouteBuilder endpoints)
    {
        return endpoints
            .MapPost(DispatcherConstants.DispatcherEndpoint, Send)
            .WithMetadata(DispatcherAuthorization.RouteMetadata)
            .WithTags("Dispatcher")
            .WithName("Send")
            .WithSummary("Send Mediator command")
            .WithDescription("Send Mediator command with JSON or MessagePack serialization")
            .Accepts<object>("application/json", "application/x-msgpack")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status500InternalServerError)
            .ExcludeFromDescription();
    }

    /// <summary>
    /// Handles incoming HTTP POST requests for dispatching mediator commands and queries.
    /// Supports both JSON and MessagePack serialization based on the Content-Type header.
    /// Defaults to JSON when no Content-Type header is specified.
    /// </summary>
    /// <param name="httpContext">The HTTP context for the current request.</param>
    /// <param name="mediator">The mediator instance used to send the deserialized request.</param>
    /// <param name="user">The claims principal representing the current user. Applied to requests that implement <see cref="IRequestPrincipal"/>.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>An <see cref="IResult"/> containing the mediator response or problem details.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "MA0051:Method is too long", Justification = "<Pending>")]
    private async Task<IResult> Send(
        HttpContext httpContext,
        [FromServices] IMediator mediator,
        ClaimsPrincipal? user = default,
        CancellationToken cancellationToken = default)
    {
        var httpRequest = httpContext.Request;

        // Return the server version on every response, including errors, so a client running a previous
        // deployment can detect the new version even when its request fails to resolve or deserialize
        if (_serverVersion is not null)
            httpContext.Response.Headers[DispatcherConstants.ServerVersionHeader] = _serverVersion;

        // Determine the content type early (default to JSON)
        var contentType = httpRequest.ContentType ?? MediaTypeNames.Application.Json;
        var isJson = !contentType.StartsWith(MessagePackDefaults.MessagePackContentType, StringComparison.OrdinalIgnoreCase);

        // Start telemetry activity for the receive operation
        using var activity = DispatcherTelemetry.Source.StartActivity(
            name: DispatcherTelemetry.ReceiveOperation,
            kind: ActivityKind.Internal);

        // Add user information to telemetry if available
        var userName = user?.Identity?.Name;
        activity?.SetTag(DispatcherTelemetry.UserNameTag, userName);

        // Add the client version to telemetry, used to see how many clients still run a previous deployment
        if (activity is not null && TryReadClientVersion(httpRequest, out var clientVersion))
            activity.SetTag(DispatcherTelemetry.ClientVersionTag, clientVersion);

        // Log the received request with user information
        using var scope = _logger.BeginScope("Dispatch received: {UserName}", userName);

        try
        {
            // Resolve the request type
            var requestType = ReadTypeHeader(httpRequest, out var message);

            // Add request type information to telemetry, a denied request is traced with its type
            activity?.SetTag(DispatcherTelemetry.RequestTypeTag, requestType?.FullName);

            // Authorize before the body is read, an unresolved type gets the route authorization
            if (!await _authorization.AuthorizeAsync(httpContext, requestType).ConfigureAwait(false))
            {
                LogRequestNotAuthorized(_logger, requestType?.FullName);

                // error.type is the status code, such as 401, 403 or the redirect of cookie authentication
                activity?.SetStatus(ActivityStatusCode.Error, "Not authorized");
                activity?.SetTag("error.type", httpContext.Response.StatusCode.ToString(CultureInfo.InvariantCulture));

                return NotAuthorized(httpContext.Response, isJson);
            }

            // authorization can authenticate more schemes, which replaces the user
            user = httpContext.User;
            using var authorizedScope = TrackAuthorizedUser(activity, userName, user);

            if (requestType is null)
                return BadRequest(message, isJson);

            var request = (isJson)
                ? await ReadJsonBody(httpContext, requestType, cancellationToken).ConfigureAwait(false)
                : await ReadMessagePack(httpContext, requestType, cancellationToken).ConfigureAwait(false);

            if (request == null)
            {
                LogFailedToDeserializeRequest(_logger, requestType.Name);
                return BadRequest($"Failed to deserialize request of type: {requestType.Name}", isJson);
            }

            // Apply current user principal if supported
            if (request is IRequestPrincipal requestPrincipal)
                requestPrincipal.ApplyPrincipal(user);

            // Apply current request context if supported
            if (request is IRequestContext requestContext)
                requestContext.ApplyContext(httpContext);

            var response = await mediator
                .Send(request, cancellationToken)
                .ConfigureAwait(false);

            if (response == null)
            {
                httpContext.Response.StatusCode = StatusCodes.Status204NoContent;
                return Results.Empty;
            }

            // Determine response type from the request, used for serialization
            Type? responseType = null;
            if (request is IResponseType responseInstance)
                responseType = responseInstance.ResponseType;

            activity?.SetStatus(ActivityStatusCode.Ok);

            return isJson
                ? TypedResults.Ok(response)
                : new MessagePackResult(response, valueType: responseType);
        }
        catch (Exception ex)
        {
            LogError(_logger, ex, nameof(Send), ex.Message);
            DispatcherTelemetry.RecordException(activity, ex);

            return ExceptionResult(ex, isJson);
        }
    }


    /// <summary>
    /// Updates the telemetry and logging user name when authorization authenticated a different user.
    /// </summary>
    /// <param name="activity">The receive activity, or <see langword="null"/> when the request is not traced.</param>
    /// <param name="userName">The user name authenticated by the authentication middleware.</param>
    /// <param name="user">The user after the request is authorized.</param>
    /// <returns>A logging scope with the authorized user name; or <see langword="null"/> when the user name did not change.</returns>
    /// <remarks>
    /// An authorization policy of the request type, such as <c>[Authorize(AuthenticationSchemes = "...")]</c>, can
    /// authenticate a scheme that the authentication middleware did not.
    /// </remarks>
    private IDisposable? TrackAuthorizedUser(Activity? activity, string? userName, ClaimsPrincipal user)
    {
        var authorizedName = user.Identity?.Name;
        if (string.Equals(authorizedName, userName, StringComparison.Ordinal))
            return null;

        activity?.SetTag(DispatcherTelemetry.UserNameTag, authorizedName);

        return _logger.BeginScope("Dispatch authorized: {UserName}", authorizedName);
    }

    /// <summary>
    /// Reads and validates the request type header from the HTTP request.
    /// </summary>
    /// <param name="httpRequest">The HTTP request to read the header from.</param>
    /// <param name="message">An error message if the header is missing, empty, or references an unknown type; otherwise, <c>null</c>.</param>
    /// <returns>The resolved <see cref="Type"/> if successful; otherwise, <c>null</c>.</returns>
    private Type? ReadTypeHeader(HttpRequest httpRequest, out string? message)
    {
        message = null;

        // read the request type header
        if (!httpRequest.Headers.TryGetValue(DispatcherConstants.RequestTypeHeader, out var requestTypeHeader))
        {
            LogMissingHeader(_logger, DispatcherConstants.RequestTypeHeader);
            message = $"Missing {DispatcherConstants.RequestTypeHeader} header";
            return null;
        }

        // use first value from header
        var requestTypeName = requestTypeHeader.FirstOrDefault();
        if (string.IsNullOrEmpty(requestTypeName))
        {
            LogEmptyHeader(_logger, DispatcherConstants.RequestTypeHeader);
            message = $"Empty {DispatcherConstants.RequestTypeHeader} header";
            return null;
        }

        // Resolve the request type
        var requestType = Type.GetType(requestTypeName, throwOnError: false, ignoreCase: true);
        if (requestType is null)
        {
            LogUnableToResolveRequestType(_logger, requestTypeName);
            message = $"Unable to resolve request type: {requestTypeName}";
            return null;
        }

        // The header is client input, only create types the mediator can dispatch
        if (!IsRequestType(requestType))
        {
            LogUnsupportedRequestType(_logger, requestTypeName);
            message = $"Unsupported request type: {requestTypeName}";
            return null;
        }

        return requestType;
    }

    /// <summary>
    /// Reads the client version header from the HTTP request.
    /// </summary>
    /// <param name="httpRequest">The HTTP request to read the header from.</param>
    /// <param name="clientVersion">The client version when the header is present and valid; otherwise, <c>null</c>.</param>
    /// <returns><see langword="true"/> when the header holds a valid version; otherwise, <see langword="false"/>.</returns>
    /// <remarks>
    /// The header is client input, so a value that is too long or has characters a version does not use is ignored.
    /// </remarks>
    private static bool TryReadClientVersion(HttpRequest httpRequest, [NotNullWhen(true)] out string? clientVersion)
    {
        clientVersion = null;

        if (!httpRequest.Headers.TryGetValue(DispatcherConstants.ClientVersionHeader, out var values))
            return false;

        var value = values.FirstOrDefault();
        if (!DispatcherConstants.IsValidVersion(value))
            return false;

        clientVersion = value;
        return true;
    }

    /// <summary>
    /// Determines whether the type is a concrete request type that the mediator can dispatch.
    /// </summary>
    /// <param name="type">The type resolved from the request type header.</param>
    /// <returns><see langword="true"/> if the type is a concrete <see cref="IRequest"/>; otherwise, <see langword="false"/>.</returns>
    private static bool IsRequestType(Type type)
        => !type.IsAbstract
        && !type.ContainsGenericParameters
        && typeof(IRequest).IsAssignableFrom(type);


    /// <summary>
    /// Deserializes the HTTP request body as JSON.
    /// </summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <param name="requestType">The type to deserialize the JSON into.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="ValueTask{TResult}"/> representing the deserialized object, or <c>null</c> if deserialization fails.</returns>
    private static ValueTask<object?> ReadJsonBody(HttpContext context, Type requestType, CancellationToken cancellationToken)
    {
        var jsonOptions = context.RequestServices.GetService<JsonSerializerOptions>();

        return JsonSerializer.DeserializeAsync(context.Request.Body, requestType, jsonOptions, cancellationToken);
    }

    /// <summary>
    /// Deserializes the HTTP request body as MessagePack.
    /// </summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <param name="requestType">The type to deserialize the MessagePack data into.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="ValueTask{TResult}"/> representing the deserialized object, or <c>null</c> if deserialization fails.</returns>
    private static ValueTask<object?> ReadMessagePack(HttpContext context, Type requestType, CancellationToken cancellationToken)
    {
        var messagePackOptions = context.RequestServices.GetService<MessagePackSerializerOptions>()
            ?? MessagePackDefaults.DefaultSerializerOptions;

        return MessagePackSerializer.DeserializeAsync(requestType, context.Request.Body, messagePackOptions, cancellationToken);
    }


    /// <summary>
    /// Creates a bad request (400) problem details response.
    /// </summary>
    /// <param name="detail">The detailed error message describing the bad request.</param>
    /// <param name="isJson">If <c>true</c>, returns JSON format; otherwise, returns MessagePack format.</param>
    /// <returns>An <see cref="IResult"/> containing the problem details with status code 400.</returns>
    private static IResult BadRequest(string? detail, bool isJson = false)
    {
        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Bad Request",
            Detail = detail,
        };

        return isJson
            ? TypedResults.Json<ProblemDetails>(problemDetails, contentType: MediaTypeNames.Application.ProblemJson, statusCode: problemDetails.Status)
            : new MessagePackResult(problemDetails, statusCode: problemDetails.Status);
    }

    /// <summary>
    /// Creates the response for a request that failed authorization.
    /// </summary>
    /// <param name="response">The HTTP response, with the status code set by the authorization result handler.</param>
    /// <param name="isJson">If <c>true</c>, returns JSON format; otherwise, returns MessagePack format.</param>
    /// <returns>
    /// A problem details result for an unauthorized (401) or forbidden (403) status with an empty body; otherwise, an empty
    /// result that keeps the response of the result handler, such as a redirect to a login page.
    /// </returns>
    private static IResult NotAuthorized(HttpResponse response, bool isJson = false)
    {
        // the result handler or authentication handler already wrote a response
        if (response.HasStarted || response.ContentType is not null || response.ContentLength > 0)
            return Results.Empty;

        var (title, detail) = response.StatusCode switch
        {
            StatusCodes.Status401Unauthorized => ("Unauthorized", "Authentication is required to send the request."),
            StatusCodes.Status403Forbidden => ("Forbidden", "The user is not authorized to send the request."),
            _ => (null, null),
        };

        if (title is null)
            return Results.Empty;

        var problemDetails = new ProblemDetails
        {
            Status = response.StatusCode,
            Title = title,
            Detail = detail,
        };

        return isJson
            ? TypedResults.Json<ProblemDetails>(problemDetails, contentType: MediaTypeNames.Application.ProblemJson, statusCode: problemDetails.Status)
            : new MessagePackResult(problemDetails, statusCode: problemDetails.Status);
    }

    /// <summary>
    /// Creates a problem details response from an exception.
    /// </summary>
    /// <param name="exception">The exception to convert to problem details.</param>
    /// <param name="isJson">If <c>true</c>, returns JSON format; otherwise, returns MessagePack format.</param>
    /// <returns>An <see cref="IResult"/> containing the problem details derived from the exception with the appropriate status code.</returns>
    private static IResult ExceptionResult(Exception exception, bool isJson = false)
    {
        var problemDetails = exception.ToProblemDetails();

        return isJson
            ? TypedResults.Json<ProblemDetails>(problemDetails, contentType: MediaTypeNames.Application.ProblemJson, statusCode: problemDetails.Status)
            : new MessagePackResult(problemDetails, statusCode: problemDetails.Status);
    }

    [LoggerMessage(LogLevel.Warning, "Failed to deserialize request of type: {requestType}")]
    private static partial void LogFailedToDeserializeRequest(ILogger logger, string requestType);

    [LoggerMessage(LogLevel.Warning, "Missing {header} header")]
    private static partial void LogMissingHeader(ILogger logger, string header);

    [LoggerMessage(LogLevel.Warning, "Empty {header} header")]
    private static partial void LogEmptyHeader(ILogger logger, string header);

    [LoggerMessage(LogLevel.Warning, "Unable to resolve request type: {requestType}")]
    private static partial void LogUnableToResolveRequestType(ILogger logger, string requestType);

    [LoggerMessage(LogLevel.Warning, "Unsupported request type: {requestType}")]
    private static partial void LogUnsupportedRequestType(ILogger logger, string requestType);

    [LoggerMessage(LogLevel.Warning, "The application version is not sent in the {header} header, it must be at most 128 printable ASCII characters")]
    private static partial void LogInvalidServerVersion(ILogger logger, string header);

    [LoggerMessage(LogLevel.Information, "Dispatch request not authorized: {requestType}")]
    private static partial void LogRequestNotAuthorized(ILogger logger, string? requestType);

    [LoggerMessage(LogLevel.Error, "Error {methodName}: {errorMessage}")]
    private static partial void LogError(ILogger logger, Exception exception, string methodName, string errorMessage);
}

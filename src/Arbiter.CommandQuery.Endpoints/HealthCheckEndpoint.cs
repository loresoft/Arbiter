using System.Security.Claims;

using Arbiter.CommandQuery.Commands;
using Arbiter.CommandQuery.Models;
using Arbiter.Server;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Arbiter.CommandQuery.Endpoints;

/// <summary>
/// Defines the diagnostics route backed by a command handler: <c>health-check</c>.
/// </summary>
/// <param name="logger">The logger used for diagnostics endpoint operations.</param>
/// <param name="options">The diagnostics options whose authorization policy and conventions are applied to the route.</param>
/// <remarks>
/// <para>
/// Registered by <see cref="EndpointServiceExtensions.AddEndpointRoutes"/> as a keyed <see cref="IEndpointRoute"/>
/// with <see cref="DiagnosticsEndpoint.ServiceKey"/>, so this route is mapped by <see cref="DiagnosticsEndpoint"/>,
/// next to its own routes, only when <c>AddDiagnosticRoutes</c> is also used.
/// </para>
/// <para>
/// The route requires <see cref="DiagnosticsEndpointOptions.AuthorizationPolicy"/> and is customized by
/// <see cref="DiagnosticsEndpointOptions.ConfigureEndpoint"/>, like every diagnostics route.
/// </para>
/// <para>
/// The handler for <see cref="HealthCheckCommand"/> is provided by Arbiter.Health. The <c>config-debugger</c> route
/// is provided by <see cref="DiagnosticsEndpoint"/> in Arbiter.Server.
/// </para>
/// </remarks>
public partial class HealthCheckEndpoint(ILogger<HealthCheckEndpoint> logger, IOptions<DiagnosticsEndpointOptions>? options = null) : IEndpointRoute
{
    private readonly ILogger<HealthCheckEndpoint> _logger = logger;
    private readonly DiagnosticsEndpointOptions _options = options?.Value ?? new DiagnosticsEndpointOptions();

    /// <summary>
    /// Adds the <c>health-check</c> route to the endpoint builder.
    /// </summary>
    /// <param name="builder">The endpoint route builder.</param>
    public void AddRoutes(IEndpointRouteBuilder builder)
    {
        var route = builder
            .MapGet("health-check", HealthCheck)
            .WithTags("Diagnostics")
            .WithSummary("Health Check")
            .WithDescription("Health Check");

        _options.ApplyConventions(route);

        LogHealthCheckRouteMapped(_logger);
    }


    /// <summary>
    /// Executes the health check command and returns the current health report.
    /// </summary>
    /// <param name="httpContext">The HTTP context containing the connection and header information.</param>
    /// <param name="mediator">The mediator used to dispatch the health check command.</param>
    /// <param name="user">The current user principal.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A health report result or problem details when an error occurs.</returns>
    private async Task<Results<Ok<HealthReportModel>, ProblemHttpResult>> HealthCheck(
        HttpContext httpContext,
        [FromServices] IMediator mediator,
        ClaimsPrincipal? user = default,
        CancellationToken cancellationToken = default)
    {
        LogHealthCheckRequested(_logger, user?.Identity?.Name ?? "anonymous");

        try
        {
            var command = new HealthCheckCommand(user);
            command.ApplyContext(httpContext);

            var result = await mediator.Send(command, cancellationToken).ConfigureAwait(false);

            return TypedResults.Ok(result);
        }
        catch (Exception ex)
        {
            LogEndPointException(_logger, ex, ex.Message);

            var details = ex.ToProblemDetails(httpContext);
            return TypedResults.Problem(details);
        }
    }


    [LoggerMessage(1, LogLevel.Information, "Diagnostics route mapped: health-check")]
    static partial void LogHealthCheckRouteMapped(ILogger logger);

    [LoggerMessage(3, LogLevel.Information, "Health check requested by {UserName}")]
    static partial void LogHealthCheckRequested(ILogger logger, string userName);

    [LoggerMessage(7, LogLevel.Error, "Error processing request: {ErrorMessage}")]
    static partial void LogEndPointException(ILogger logger, Exception exception, string errorMessage);
}

using System.Net;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Arbiter.CommandQuery.Endpoints;

/// <summary>
/// Handles <see cref="LocalhostAuthorizationRequirement"/> by succeeding only when the current request's
/// remote IP address is a loopback address (127.0.0.1, ::1).
/// </summary>
/// <param name="logger">The logger used to record failed localhost authorization checks.</param>
public partial class LocalhostAuthorizationHandler(ILogger<LocalhostAuthorizationHandler> logger)
    : AuthorizationHandler<LocalhostAuthorizationRequirement>
{
    private readonly ILogger<LocalhostAuthorizationHandler> _logger = logger;

    /// <inheritdoc />
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        LocalhostAuthorizationRequirement requirement)
    {
        var httpContext = context.Resource as HttpContext;
        var remoteIpAddress = httpContext?.Connection.RemoteIpAddress;

        if (remoteIpAddress is not null && IPAddress.IsLoopback(remoteIpAddress))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var remoteIpAddressText = remoteIpAddress?.ToString() ?? "unknown";
        LogLocalhostAuthorizationFailed(_logger, remoteIpAddressText);

        return Task.CompletedTask;
    }

    [LoggerMessage(1, LogLevel.Warning, "Localhost authorization failed for remote IP address {RemoteIpAddress}")]
    private static partial void LogLocalhostAuthorizationFailed(ILogger logger, string remoteIpAddress);
}

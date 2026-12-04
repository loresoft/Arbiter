using System.Security.Claims;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Arbiter.Server;

/// <summary>
/// Defines diagnostics and operational API endpoints.
/// </summary>
/// <param name="logger">The logger used for diagnostics endpoint operations.</param>
/// <param name="options">The options used to control which routes are exposed and how they are authorized.</param>
/// <remarks>
/// <para>
/// Routes are exposed based on <see cref="DiagnosticsEndpointOptions"/>. The <c>config-debugger</c>,
/// <c>config-reload</c> and <c>cache-clear</c> routes are disabled unless explicitly enabled. By default, all exposed routes require the
/// prebuilt <see cref="LocalhostAuthorizationDefaults.PolicyName"/> authorization policy, which restricts access to
/// requests originating from a loopback address.
/// </para>
/// <para>
/// The <c>claims-check</c> route redacts the header, cookie and claim values configured by
/// <see cref="DiagnosticsEndpointOptions.Redaction"/>.
/// </para>
/// <para>
/// Other packages add diagnostics routes by registering a keyed <see cref="IEndpointRoute"/> with
/// <see cref="ServiceKey"/>. Those routes are mapped into the same route group, and only when this endpoint is mapped.
/// </para>
/// </remarks>
public partial class DiagnosticsEndpoint(
    ILogger<DiagnosticsEndpoint> logger,
    IOptions<DiagnosticsEndpointOptions>? options = null) : IEndpointRoute
{
    /// <summary>
    /// The service key of the keyed <see cref="IEndpointRoute"/> registrations that add routes to the diagnostics endpoint.
    /// </summary>
    public const string ServiceKey = "Arbiter.Server.Diagnostics";

    private readonly ILogger<DiagnosticsEndpoint> _logger = logger;
    private readonly DiagnosticsEndpointOptions _options = options?.Value ?? new DiagnosticsEndpointOptions();

    /// <summary>
    /// Adds the enabled diagnostics and operational routes to the endpoint builder.
    /// </summary>
    /// <param name="builder">The endpoint route builder.</param>
    public void AddRoutes(IEndpointRouteBuilder builder)
    {
        // map diagnostics routes added by other packages, such as Arbiter.CommandQuery.Endpoints
        foreach (var route in builder.ServiceProvider.GetKeyedServices<IEndpointRoute>(ServiceKey))
            route.AddRoutes(builder);

        if (_options.ConfigurationEnabled)
        {
            var route = builder
                .MapGet("config-debugger", ConfigurationDebugger)
                .WithTags("Diagnostics")
                .WithSummary("Show configuration")
                .WithDescription("Show configuration");

            _options.ApplyConventions(route, _options.ConfigurationPolicy, _options.ConfigureConfigurationEndpoint);
        }

        if (_options.ConfigurationReloadEnabled)
        {
            var route = builder
                .MapGet("config-reload", ConfigurationReload)
                .WithTags("Diagnostics")
                .WithSummary("Reload configuration")
                .WithDescription("Reload configuration from all configuration providers");

            _options.ApplyConventions(route, _options.ConfigurationReloadPolicy, _options.ConfigureConfigurationReloadEndpoint);
        }

        if (_options.ClaimsCheckEnabled)
        {
            var route = builder
                .MapGet("claims-check", ClaimsCheck)
                .WithTags("Diagnostics")
                .WithSummary("Claims Check")
                .WithDescription("Claims Check");

            _options.ApplyConventions(route, _options.ClaimsCheckPolicy, _options.ConfigureClaimsCheckEndpoint);
        }

        if (_options.CacheClearEnabled)
        {
            var route = builder
                .MapGet("cache-clear", CacheClear)
                .WithTags("Diagnostics")
                .WithSummary("Clear Cache")
                .WithDescription("Clear Cache");

            _options.ApplyConventions(route, _options.CacheClearPolicy, _options.ConfigureCacheClearEndpoint);
        }

        LogDiagnosticsRoutesMapped(
            _logger,
            _options.ConfigurationEnabled,
            _options.ConfigurationReloadEnabled,
            _options.ClaimsCheckEnabled,
            _options.CacheClearEnabled);
    }


    /// <summary>
    /// Returns configuration entries as key, value, and provider records.
    /// </summary>
    /// <param name="httpContext">The HTTP context for the current request.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="user">The current user principal.</param>
    /// <returns>The configuration entries ordered by key, or problem details when an error occurs.</returns>
    private Results<Ok<IReadOnlyList<ConfigurationEntry>>, ProblemHttpResult> ConfigurationDebugger(
        HttpContext httpContext,
        [FromServices] IConfiguration configuration,
        ClaimsPrincipal? user = default)
    {
        LogConfigurationDebugRequested(_logger, user?.Identity?.Name ?? "anonymous");

        try
        {
            IReadOnlyList<ConfigurationEntry> entries = ReadConfiguration(configuration);
            return TypedResults.Ok(entries);
        }
        catch (Exception ex)
        {
            LogEndPointException(_logger, ex, ex.Message);

            var details = ex.ToProblemDetails(httpContext);
            return TypedResults.Problem(details);
        }
    }

    /// <summary>
    /// Reloads the configuration from every configuration provider, such as Azure Key Vault, and signals the change.
    /// </summary>
    /// <param name="httpContext">The HTTP context for the current request.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="user">The current user principal.</param>
    /// <returns>A result indicating whether the configuration was reloaded.</returns>
    /// <remarks>
    /// <see cref="IConfigurationRoot.Reload"/> loads each provider in turn and then triggers the configuration
    /// change token, so <see cref="IOptionsMonitor{TOptions}"/> and <see cref="IOptionsSnapshot{TOptions}"/>
    /// pick up the new values. <see cref="IOptions{TOptions}"/> values are cached for the application's lifetime
    /// and are not refreshed.
    /// </remarks>
    private IResult ConfigurationReload(
        HttpContext httpContext,
        [FromServices] IConfiguration configuration,
        ClaimsPrincipal? user = default)
    {
        LogConfigurationReloadRequested(_logger, user?.Identity?.Name ?? "anonymous");

        try
        {
            if (configuration is not IConfigurationRoot root)
            {
                LogConfigurationRootUnavailable(_logger);
                return TypedResults.NoContent();
            }

            root.Reload();

            return TypedResults.Ok("Configuration reloaded by request");
        }
        catch (Exception ex)
        {
            LogEndPointException(_logger, ex, ex.Message);

            var details = ex.ToProblemDetails(httpContext);
            return TypedResults.Problem(details);
        }
    }

    /// <summary>
    /// Returns request headers, cookies and the current user's claims, with configured values redacted.
    /// </summary>
    /// <param name="httpContext">The HTTP context containing the incoming request headers.</param>
    /// <param name="user">The current user principal.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A claim result containing request headers and claim type/value pairs, or problem details when an error occurs.</returns>
    private async Task<Results<Ok<ClaimResult>, ProblemHttpResult>> ClaimsCheck(
        HttpContext httpContext,
        ClaimsPrincipal? user = default,
        CancellationToken cancellationToken = default)
    {
        LogClaimsCheckRequested(_logger, user?.Identity?.Name ?? "anonymous");

        try
        {
            var redaction = _options.Redaction;

            var request = httpContext.Request;
            var connection = httpContext.Connection;

            var headers = request.Headers
                .SelectMany(h => h.Value, (h, v) => new RequestValue { Key = h.Key, Value = redaction.Redact(RedactionTarget.Header, h.Key, v) })
                .OrderBy(c => c.Key, StringComparer.Ordinal)
                .ThenBy(c => c.Value, StringComparer.Ordinal)
                .ToList();

            var cookies = request.Cookies
                .Select(c => new RequestValue { Key = c.Key, Value = redaction.Redact(RedactionTarget.Cookie, c.Key, c.Value) })
                .OrderBy(c => c.Key, StringComparer.Ordinal)
                .ToList();

            var claims = user?.Claims
                .Select(c => new ClaimType { Type = c.Type, Value = redaction.Redact(RedactionTarget.Claim, c.Type, c.Value) })
                .OrderBy(c => c.Type, StringComparer.Ordinal)
                .ToList();

            var results = new ClaimResult
            {
                TraceId = httpContext.TraceIdentifier,
                Scheme = request.Scheme,
                Host = request.Host.Value,

                UserName = user?.Identity?.Name ?? "Anonymous",
                AuthenticationType = user?.Identity?.AuthenticationType ?? "None",

                Headers = headers,
                Cookies = cookies,
                Claims = claims,

                RemoteIpAddress = connection.RemoteIpAddress?.ToString() ?? "Unknown",
                RemotePort = connection.RemotePort,
                LocalIpAddress = connection.LocalIpAddress?.ToString() ?? "Unknown",
                LocalPort = connection.LocalPort,
            };

            return TypedResults.Ok(results);
        }
        catch (Exception ex)
        {
            LogEndPointException(_logger, ex, ex.Message);

            var details = ex.ToProblemDetails(httpContext);
            return TypedResults.Problem(details);
        }
    }

    /// <summary>
    /// Clears cached entries by invalidating the specified cache tags, or all tags when none are specified.
    /// </summary>
    /// <param name="httpContext">The HTTP context for the current request.</param>
    /// <param name="hybridCache">The configured hybrid cache instance.</param>
    /// <param name="tags">The cache tags to invalidate. When empty, all cache entries are invalidated.</param>
    /// <param name="user">The current user principal.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A result indicating whether the cache was cleared.</returns>
    private async Task<IResult> CacheClear(
        HttpContext httpContext,
        [FromServices] HybridCache? hybridCache = null,
        [FromQuery(Name = "tag")] string[]? tags = null,
        ClaimsPrincipal? user = default,
        CancellationToken cancellationToken = default)
    {
        LogCacheClearRequested(
            _logger,
            user?.Identity?.Name ?? "anonymous",
            tags != null ? string.Join(", ", tags) : "all");

        try
        {
            if (hybridCache == null)
            {
                LogHybridCacheUnavailable(_logger);
                return TypedResults.NoContent();
            }

            // no tags specified, clear everything using the wildcard tag
            var cacheTags = tags?.Where(t => !string.IsNullOrWhiteSpace(t)).ToArray();
            if (cacheTags is null || cacheTags.Length == 0)
                cacheTags = ["*"];

            await hybridCache.RemoveByTagAsync(cacheTags, cancellationToken).ConfigureAwait(false);

            return TypedResults.Ok("Cache cleared by request");
        }
        catch (Exception ex)
        {
            LogEndPointException(_logger, ex, ex.Message);

            var details = ex.ToProblemDetails(httpContext);
            return TypedResults.Problem(details);
        }
    }


    /// <summary>
    /// Flattens the configuration into entries, each resolved from the last provider that supplies its key.
    /// </summary>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The configuration entries ordered by key; empty when the providers cannot be resolved.</returns>
    private List<ConfigurationEntry> ReadConfiguration(IConfiguration configuration)
    {
        var entries = new List<ConfigurationEntry>();

        if (configuration is not IConfigurationRoot root)
        {
            LogConfigurationRootUnavailable(_logger);
            return entries;
        }

        IConfigurationProvider[] providers = [.. root.Providers];

        AddEntries(root.GetChildren(), providers, entries);

        // every key path is visited once, so the unstable sort cannot reorder equal keys
        entries.Sort(static (x, y) => string.CompareOrdinal(x.Key, y.Key));

        return entries;
    }

    private static void AddEntries(
        IEnumerable<IConfigurationSection> sections,
        IConfigurationProvider[] providers,
        List<ConfigurationEntry> entries)
    {
        foreach (var section in sections)
        {
            // providers are applied in order, so the last one that has the key supplies its value;
            // keys no provider has, such as a parent section, are skipped
            for (var i = providers.Length - 1; i >= 0; i--)
            {
                if (!providers[i].TryGet(section.Path, out var value))
                    continue;

                ConfigurationEntry entry = new()
                {
                    Key = section.Path,
                    Value = value,
                    Provider = providers[i].ToString(),
                };
                entries.Add(entry);

                break;
            }

            AddEntries(section.GetChildren(), providers, entries);
        }
    }


    [LoggerMessage(1, LogLevel.Information, "Diagnostics routes mapped; config-debugger: {ConfigurationEnabled}, config-reload: {ConfigurationReloadEnabled}, claims-check: {ClaimsCheckEnabled}, cache-clear: {CacheClearEnabled}")]
    static partial void LogDiagnosticsRoutesMapped(
        ILogger logger,
        bool configurationEnabled,
        bool configurationReloadEnabled,
        bool claimsCheckEnabled,
        bool cacheClearEnabled);

    [LoggerMessage(2, LogLevel.Information, "Configuration debug requested by {UserName}")]
    static partial void LogConfigurationDebugRequested(ILogger logger, string userName);

    [LoggerMessage(4, LogLevel.Information, "Claims check requested by {UserName}")]
    static partial void LogClaimsCheckRequested(ILogger logger, string userName);

    [LoggerMessage(5, LogLevel.Information, "Cache clear requested by {UserName} for tags: {Tags}")]
    static partial void LogCacheClearRequested(ILogger logger, string userName, string tags);

    [LoggerMessage(6, LogLevel.Warning, "HybridCache service is not available. Cache clear operation cannot be performed.")]
    static partial void LogHybridCacheUnavailable(ILogger logger);

    [LoggerMessage(7, LogLevel.Error, "Error processing request: {ErrorMessage}")]
    static partial void LogEndPointException(ILogger logger, Exception exception, string errorMessage);

    [LoggerMessage(8, LogLevel.Warning, "Configuration is not an IConfigurationRoot. Unable to access the configuration providers.")]
    static partial void LogConfigurationRootUnavailable(ILogger logger);

    [LoggerMessage(9, LogLevel.Information, "Configuration reload requested by {UserName}")]
    static partial void LogConfigurationReloadRequested(ILogger logger, string userName);
}

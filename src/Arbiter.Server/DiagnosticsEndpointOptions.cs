using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Arbiter.Server;

/// <summary>
/// Options used to control which <see cref="DiagnosticsEndpoint"/> routes are exposed and how they are authorized.
/// </summary>
/// <remarks>
/// <para>
/// Diagnostics routes expose sensitive operational information. The configuration, configuration reload and cache
/// clear routes are disabled by default and must be explicitly enabled.
/// </para>
/// <para>
/// Routes added by other packages, such as the <c>health-check</c> route of Arbiter.CommandQuery.Endpoints, require
/// <see cref="AuthorizationPolicy"/> and are customized by <see cref="ConfigureEndpoint"/>.
/// </para>
/// </remarks>
public class DiagnosticsEndpointOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether the <c>config-debugger</c> route is exposed.
    /// </summary>
    /// <value><see langword="true"/> to expose the route; otherwise <see langword="false"/>. The default is <see langword="false"/>.</value>
    /// <remarks>
    /// This route returns every configuration value, including connection strings and secrets sourced from
    /// configuration providers. It is disabled by default and should be restricted to administrators.
    /// </remarks>
    public bool ConfigurationEnabled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the <c>config-reload</c> route is exposed.
    /// </summary>
    /// <value><see langword="true"/> to expose the route; otherwise <see langword="false"/>. The default is <see langword="false"/>.</value>
    /// <remarks>
    /// This route reloads every configuration provider, such as Azure Key Vault, and signals the configuration
    /// change so options monitors pick up the new values. Each request calls the remote configuration sources,
    /// which can be throttled. It is disabled by default and should be restricted to administrators.
    /// </remarks>
    public bool ConfigurationReloadEnabled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the <c>claims-check</c> route is exposed.
    /// </summary>
    /// <value><see langword="true"/> to expose the route; otherwise <see langword="false"/>. The default is <see langword="true"/>.</value>
    /// <remarks>
    /// This route only returns the headers, cookies and claims of the calling request, with the values configured
    /// by <see cref="Redaction"/> redacted.
    /// </remarks>
    public bool ClaimsCheckEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the <c>cache-clear</c> route is exposed.
    /// </summary>
    /// <value><see langword="true"/> to expose the route; otherwise <see langword="false"/>. The default is <see langword="false"/>.</value>
    /// <remarks>
    /// When no cache tags are specified, this route invalidates the entire cache, which can cause a significant
    /// load spike. It is disabled by default and should be restricted to administrators.
    /// </remarks>
    public bool CacheClearEnabled { get; set; }


    /// <summary>
    /// Gets the options used to redact header, cookie and claim values returned by the <c>claims-check</c> route.
    /// </summary>
    /// <remarks>
    /// By default the <c>Authorization</c>, <c>Proxy-Authorization</c> and <c>Cookie</c> headers and the
    /// <c>.AspNetCore.*</c> cookies are redacted.
    /// </remarks>
    public RedactionOptions Redaction { get; } = new();

    /// <summary>
    /// Gets or sets the default authorization policy name applied to all exposed diagnostics routes.
    /// </summary>
    /// <value>
    /// The authorization policy name, or <see langword="null"/> to only require an authenticated user. The default
    /// is <see cref="LocalhostAuthorizationDefaults.PolicyName"/>.
    /// </value>
    public string? AuthorizationPolicy { get; set; } = LocalhostAuthorizationDefaults.PolicyName;

    /// <summary>
    /// Gets or sets the authorization policy name for the <c>config-debugger</c> route.
    /// </summary>
    /// <value>The authorization policy name, or <see langword="null"/> to use <see cref="AuthorizationPolicy"/>.</value>
    public string? ConfigurationPolicy { get; set; }

    /// <summary>
    /// Gets or sets the authorization policy name for the <c>config-reload</c> route.
    /// </summary>
    /// <value>The authorization policy name, or <see langword="null"/> to use <see cref="AuthorizationPolicy"/>.</value>
    public string? ConfigurationReloadPolicy { get; set; }

    /// <summary>
    /// Gets or sets the authorization policy name for the <c>claims-check</c> route.
    /// </summary>
    /// <value>The authorization policy name, or <see langword="null"/> to use <see cref="AuthorizationPolicy"/>.</value>
    public string? ClaimsCheckPolicy { get; set; }

    /// <summary>
    /// Gets or sets the authorization policy name for the <c>cache-clear</c> route.
    /// </summary>
    /// <value>The authorization policy name, or <see langword="null"/> to use <see cref="AuthorizationPolicy"/>.</value>
    public string? CacheClearPolicy { get; set; }


    /// <summary>
    /// Gets or sets an action used to further customize every exposed diagnostics route.
    /// </summary>
    /// <remarks>
    /// The action is invoked after the authorization policy is applied, allowing conventions such as role
    /// requirements, rate limiting, or host filtering to be added.
    /// </remarks>
    public Action<RouteHandlerBuilder>? ConfigureEndpoint { get; set; }

    /// <summary>
    /// Gets or sets an action used to further customize the <c>config-debugger</c> route.
    /// </summary>
    /// <remarks>The action is invoked after <see cref="ConfigureEndpoint"/>.</remarks>
    public Action<RouteHandlerBuilder>? ConfigureConfigurationEndpoint { get; set; }

    /// <summary>
    /// Gets or sets an action used to further customize the <c>config-reload</c> route.
    /// </summary>
    /// <remarks>The action is invoked after <see cref="ConfigureEndpoint"/>.</remarks>
    public Action<RouteHandlerBuilder>? ConfigureConfigurationReloadEndpoint { get; set; }

    /// <summary>
    /// Gets or sets an action used to further customize the <c>claims-check</c> route.
    /// </summary>
    /// <remarks>The action is invoked after <see cref="ConfigureEndpoint"/>.</remarks>
    public Action<RouteHandlerBuilder>? ConfigureClaimsCheckEndpoint { get; set; }

    /// <summary>
    /// Gets or sets an action used to further customize the <c>cache-clear</c> route.
    /// </summary>
    /// <remarks>The action is invoked after <see cref="ConfigureEndpoint"/>.</remarks>
    public Action<RouteHandlerBuilder>? ConfigureCacheClearEndpoint { get; set; }


    /// <summary>
    /// Applies the diagnostics conventions to a mapped diagnostics <paramref name="route"/>.
    /// </summary>
    /// <param name="route">The mapped diagnostics route.</param>
    /// <param name="policy">The route specific authorization policy, or <see langword="null"/> to use <see cref="AuthorizationPolicy"/>.</param>
    /// <param name="configure">The route specific customization action, invoked after <see cref="ConfigureEndpoint"/>.</param>
    /// <remarks>
    /// The route is excluded from OpenAPI descriptions and always requires authorization: the route specific
    /// <paramref name="policy"/>, else <see cref="AuthorizationPolicy"/>, else any authenticated user.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="route"/> is <see langword="null"/>.</exception>
    public void ApplyConventions(
        RouteHandlerBuilder route,
        string? policy = null,
        Action<RouteHandlerBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(route);

        // Exclude diagnostics endpoints from OpenAPI/Swagger documentation by default
        route.ExcludeFromDescription();

        // Apply the endpoint policy if specified, otherwise use the default policy from options
        var authorizationPolicy = policy ?? AuthorizationPolicy;
        if (!string.IsNullOrEmpty(authorizationPolicy))
            route.RequireAuthorization(authorizationPolicy);
        else
            route.RequireAuthorization();

        // Apply any additional endpoint configuration provided in the options or by the caller
        ConfigureEndpoint?.Invoke(route);
        configure?.Invoke(route);
    }
}

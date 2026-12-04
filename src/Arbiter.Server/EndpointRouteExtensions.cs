using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Arbiter.Server;

/// <summary>
/// Extensions for adding Arbiter endpoints to an ASP.NET Core application.
/// </summary>
public static class EndpointRouteExtensions
{
    /// <summary>
    /// Adds diagnostics endpoint routes to the specified service collection.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection" /> to add services to.</param>
    /// <param name="configure">An optional delegate used to configure the <see cref="DiagnosticsEndpointOptions"/>.</param>
    /// <returns>The <see cref="IServiceCollection"/> so that additional calls can be chained.</returns>
    /// <remarks>
    /// <para>
    /// Diagnostics routes are secure by default. The <c>health-check</c> and <c>claims-check</c> routes are exposed
    /// with the <see cref="LocalhostAuthorizationDefaults.PolicyName"/> policy, while the <c>config-debugger</c>,
    /// <c>config-reload</c> and <c>cache-clear</c> routes are disabled until explicitly enabled because they expose
    /// configuration secrets, call remote configuration sources such as Azure Key Vault, and allow invalidating the
    /// entire cache.
    /// </para>
    /// <para>
    /// The <c>claims-check</c> route redacts the values configured by <see cref="DiagnosticsEndpointOptions.Redaction"/>,
    /// which by default covers the <c>Authorization</c>, <c>Proxy-Authorization</c> and <c>Cookie</c> headers and the
    /// <c>.AspNetCore.*</c> cookies.
    /// </para>
    /// <para>
    /// The <c>health-check</c> route is added by Arbiter.CommandQuery.Endpoints when its <c>AddEndpointRoutes</c>
    /// registration is also used.
    /// </para>
    /// <example>
    /// The following example enables the configuration route, restricts it to an administrator policy and redacts an
    /// API key header from the <c>claims-check</c> route:
    /// <code>
    /// services.AddDiagnosticRoutes(options =>
    /// {
    ///     options.AuthorizationPolicy = "Diagnostics";
    ///     options.ConfigurationEnabled = true;
    ///     options.ConfigurationPolicy = "Administrator";
    ///     options.Redaction.RedactHeader("X-Api-Key");
    /// });
    /// </code>
    /// </example>
    /// </remarks>
    public static IServiceCollection AddDiagnosticRoutes(this IServiceCollection services, Action<DiagnosticsEndpointOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<DiagnosticsEndpointOptions>();

        if (configure is not null)
            services.Configure(configure);

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IAuthorizationHandler, LocalhostAuthorizationHandler>());

        services
            .AddAuthorizationBuilder()
            .AddPolicy(
                name: LocalhostAuthorizationDefaults.PolicyName,
                configurePolicy: policy => policy.Requirements.Add(new LocalhostAuthorizationRequirement())
            );

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IEndpointRoute, DiagnosticsEndpoint>());

        return services;
    }


    /// <summary>
    /// Maps route endpoints to the specified route builder. Uses service provider to get list of <see cref="IEndpointRoute"/> instances.
    /// </summary>
    /// <param name="endpoints">The <see cref="IEndpointRouteBuilder"/> to add the route to.</param>
    /// <param name="prefix">Optional route prefix.  Default is "/api"</param>
    /// <param name="serviceKey">Optional service key to get list of <see cref="IEndpointRoute"/> instances from the service provider</param>
    /// <returns>A <see cref="IEndpointConventionBuilder"/> that can be used to further customize the endpoint.</returns>
    public static IEndpointConventionBuilder MapEndpointRoutes(
        this IEndpointRouteBuilder endpoints,
        string prefix = "/api",
        string? serviceKey = null)
    {
        var routeGroup = endpoints.MapGroup(prefix);

        var endpointRoutes = string.IsNullOrEmpty(serviceKey)
            ? endpoints.ServiceProvider.GetServices<IEndpointRoute>()
            : endpoints.ServiceProvider.GetKeyedServices<IEndpointRoute>(serviceKey);

        foreach (var feature in endpointRoutes)
            feature.AddRoutes(routeGroup);

        return routeGroup;
    }
}

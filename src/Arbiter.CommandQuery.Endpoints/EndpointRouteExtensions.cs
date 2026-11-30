using Arbiter.CommandQuery;
using Arbiter.CommandQuery.Definitions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Arbiter.CommandQuery.Endpoints;

/// <summary>
/// Extensions for adding Arbiter endpoints to an ASP.NET Core application.
/// </summary>
public static class EndpointRouteExtensions
{
    /// <summary>
    /// Adds route endpoints to the specified service collection.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection" /> to add services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> so that additional calls can be chained.</returns>
    public static IServiceCollection AddEndpointRoutes(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddEnvironmentOptions();
        services.TryAddScoped<IBaseAddressResolver, BaseAddressResolver>();
        services.TryAddSingleton<IPrincipalResolver, PrincipalResolver>();

        return services;
    }

    /// <summary>
    /// Adds diagnostics endpoint routes to the specified service collection.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection" /> to add services to.</param>
    /// <param name="configure">An optional delegate used to configure the <see cref="DiagnosticsEndpointOptions"/>.</param>
    /// <returns>The <see cref="IServiceCollection"/> so that additional calls can be chained.</returns>
    /// <remarks>
    /// <para>
    /// Diagnostics routes are secure by default. The <c>health-check</c> and <c>claims-check</c> routes are exposed
    /// with the <see cref="LocalhostAuthorizationDefaults.PolicyName"/> policy, while the <c>config-debugger</c> and
    /// <c>cache-clear</c> routes are disabled until explicitly enabled because they expose configuration secrets
    /// and allow invalidating the entire cache.
    /// </para>
    /// <example>
    /// The following example enables the configuration route and restricts it to an administrator policy:
    /// <code>
    /// services.AddDiagnosticRoutes(options =>
    /// {
    ///     options.AuthorizationPolicy = "Diagnostics";
    ///     options.ConfigurationEnabled = true;
    ///     options.ConfigurationPolicy = "Administrator";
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
            .AddPolicy(LocalhostAuthorizationDefaults.PolicyName, policy => policy.Requirements.Add(new LocalhostAuthorizationRequirement()));

        services.AddSingleton<IEndpointRoute, DiagnosticsEndpoint>();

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

using Arbiter.CommandQuery.Definitions;
using Arbiter.Server;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Arbiter.CommandQuery.Endpoints;

/// <summary>
/// Extensions for adding Arbiter command and query endpoint services to an ASP.NET Core application.
/// </summary>
/// <remarks>
/// Endpoint mapping (<c>MapEndpointRoutes</c>), diagnostics (<c>AddDiagnosticRoutes</c>), request logging and
/// problem details are provided by the Arbiter.Server package in the <see cref="Arbiter.Server"/> namespace.
/// </remarks>
public static class EndpointServiceExtensions
{
    /// <summary>
    /// Adds the services used by command and query endpoints to the specified service collection.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection" /> to add services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> so that additional calls can be chained.</returns>
    /// <remarks>
    /// <para>Registers the following services:</para>
    /// <list type="bullet">
    /// <item><description><see cref="IBaseAddressResolver"/> and <see cref="IPrincipalResolver"/> backed by the current HTTP request.</description></item>
    /// <item><description>The <c>health-check</c> diagnostics route, mapped only when <c>AddDiagnosticRoutes</c> is also used.</description></item>
    /// </list>
    /// <para>
    /// No registration is needed to return <see cref="DomainException"/> status codes and errors: the exception stores
    /// them in <see cref="Exception.Data"/>, where <see cref="ProblemDetailsExtensions"/> reads them.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddEndpointRoutes(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpContextAccessor();
        services.AddEnvironmentOptions();

        services.TryAddScoped<IBaseAddressResolver, BaseAddressResolver>();
        services.TryAddSingleton<IPrincipalResolver, PrincipalResolver>();

        // Add the health-check diagnostics route, mapped only when AddDiagnosticRoutes is also used.
        services.TryAddEnumerable(ServiceDescriptor.KeyedSingleton<IEndpointRoute, HealthCheckEndpoint>(DiagnosticsEndpoint.ServiceKey));

        return services;
    }
}

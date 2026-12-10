using Arbiter.CommandQuery;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Arbiter.Dispatcher.Server;

/// <summary>
/// Provides extension methods for configuring dispatcher services and endpoints.
/// </summary>
public static class DispatcherServiceExtensions
{
    /// <summary>
    /// Adds the dispatcher service and its dependencies to the service collection.
    /// </summary>
    /// <param name="services">The service collection to add services to.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Adds the MessagePack content type to <see cref="ResponseCompressionOptions.MimeTypes"/>, keeping the default and
    /// configured types, so MessagePack responses are compressed when the application uses the response compression
    /// middleware (<c>AddResponseCompression</c> and <c>UseResponseCompression</c>). To opt out, add
    /// <see cref="MessagePackDefaults.MessagePackContentType"/> to <see cref="ResponseCompressionOptions.ExcludedMimeTypes"/>.
    /// </para>
    /// <para>
    /// The endpoint returns <see cref="Arbiter.CommandQuery.Options.EnvironmentOptions.ApplicationVersion"/> in the
    /// <see cref="DispatcherConstants.ServerVersionHeader"/> header of every response, so a WebAssembly client can detect
    /// that a new version of the application was deployed. Call <c>AddEnvironmentOptions</c> (or <c>AddCommandQuery</c>)
    /// to bind the version from configuration; otherwise it defaults to the informational version of the entry assembly.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddDispatcherService(this IServiceCollection services)
    {
        // DispatcherEndpoint reads the application version from EnvironmentOptions
        services.AddOptions();

        // Register the DispatcherService itself
        services.TryAddSingleton<DispatcherEndpoint>();

        // MessagePack Serializer Options Registration
        services.AddMessagePackOptions();

        // Compress MessagePack responses when the application uses the response compression middleware
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<ResponseCompressionOptions>, DispatcherResponseCompressionSetup>());

        return services;
    }

    /// <summary>
    /// Maps the dispatcher service endpoint to the application's request pipeline.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder to configure.</param>
    /// <returns>An endpoint convention builder that can be used to further customize the endpoint.</returns>
    /// <remarks>
    /// The authorization configured on the returned builder, such as <c>RequireAuthorization()</c>, applies to every request
    /// type except request types annotated with <c>[AllowAnonymous]</c>.
    /// </remarks>
    public static IEndpointConventionBuilder MapDispatcherService(this IEndpointRouteBuilder endpoints)
    {
        // Resolve the DispatcherEndpoint from the service provider
        var dispatcherEndpoint = endpoints.ServiceProvider.GetRequiredService<DispatcherEndpoint>();

        // Map the route using the DispatcherEndpoint
        return dispatcherEndpoint.AddRoute(endpoints);
    }
}

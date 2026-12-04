using System.Net;

using Arbiter.CommandQuery;
using Arbiter.Dispatcher.Client;
using Arbiter.Dispatcher.State;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Arbiter.Dispatcher;

/// <summary>
/// Provides extension methods for registering dispatcher services with the dependency injection container.
/// </summary>
public static class DispatcherClientExtensions
{
    /// <summary>
    /// Adds the remote MessagePack dispatcher to the service collection with configuration for the HTTP client.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <param name="configureClient">The action to configure the HTTP client with service provider.</param>
    /// <returns>The <see cref="IHttpClientBuilder"/> for further configuration of the HTTP client.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="services"/> is <c>null</c>.</exception>
    /// <remarks>
    /// This overload allows configuration of the HTTP client using both the service provider and HTTP client instance.
    /// The HTTP client is configured to use HTTP/2 by default with a fallback policy.
    /// Outside the browser, the primary handler accepts compressed responses (<see cref="DecompressionMethods.All"/>),
    /// so the server can compress MessagePack responses. In the browser, the fetch API handles compression itself.
    /// To detect when a new version of the application is deployed, chain <see cref="AddApplicationVersionHandler"/> on the returned builder.
    /// </remarks>
    public static IHttpClientBuilder AddMessagePackDispatcher(this IServiceCollection services, Action<IServiceProvider, HttpClient> configureClient)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddMessagePackDispatcher();
        return services
            .AddHttpClient<MessagePackDispatcher>((sp, client) =>
            {
                // Set HTTP/2 by default
                client.DefaultRequestVersion = HttpVersion.Version20;
                client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;

                configureClient(sp, client);
            })
            .ConfigureAutomaticDecompression();
    }

    /// <summary>
    /// Adds the remote MessagePack dispatcher to the service collection with configuration for the HTTP client.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <param name="configureClient">The action to configure the HTTP client.</param>
    /// <returns>The <see cref="IHttpClientBuilder"/> for further configuration of the HTTP client.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="services"/> is <c>null</c>.</exception>
    /// <remarks>
    /// This overload allows configuration of the HTTP client using the HTTP client instance only.
    /// The HTTP client is configured to use HTTP/2 by default with a fallback policy.
    /// Outside the browser, the primary handler accepts compressed responses (<see cref="DecompressionMethods.All"/>),
    /// so the server can compress MessagePack responses. In the browser, the fetch API handles compression itself.
    /// To detect when a new version of the application is deployed, chain <see cref="AddApplicationVersionHandler"/> on the returned builder.
    /// </remarks>
    public static IHttpClientBuilder AddMessagePackDispatcher(this IServiceCollection services, Action<HttpClient> configureClient)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddMessagePackDispatcher();
        return services
            .AddHttpClient<MessagePackDispatcher>(client =>
            {
                // Set HTTP/2 by default
                client.DefaultRequestVersion = HttpVersion.Version20;
                client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;

                configureClient(client);
            })
            .ConfigureAutomaticDecompression();
    }

    /// <summary>
    /// Adds the remote MessagePack dispatcher to the service collection without HTTP client configuration.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> so that additional calls can be chained.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="services"/> is <c>null</c>.</exception>
    /// <remarks>
    /// <para>This method registers the remote dispatcher without configuring the HTTP client.
    /// The client must register the <see cref="MessagePackDispatcher"/> with the correct <see cref="HttpClient"/> separately.</para>
    /// <para>Registered services include:</para>
    /// <list type="bullet">
    /// <item><description>MessagePack serializer options (singleton)</description></item>
    /// <item><description><see cref="IDispatcher"/> implementation (transient)</description></item>
    /// <item><description><see cref="IDispatcherDataService"/> implementation (transient)</description></item>
    /// <item><description>Model state management services (scoped)</description></item>
    /// </list>
    /// </remarks>
    public static IServiceCollection AddMessagePackDispatcher(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // MessagePack Serializer Options Registration
        services.AddMessagePackOptions();

        // up to client to register MessagePackDispatcher with correct HttpClient
        services.TryAddTransient<IDispatcher>(sp => sp.GetRequiredService<MessagePackDispatcher>());

        services.AddDispatcherServices();

        return services;
    }


    /// <summary>
    /// Adds the remote JSON dispatcher to the service collection with configuration for the HTTP client.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <param name="configureClient">The action to configure the HTTP client with service provider.</param>
    /// <returns>The <see cref="IHttpClientBuilder"/> for further configuration of the HTTP client.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="services"/> is <c>null</c>.</exception>
    /// <remarks>
    /// This overload allows configuration of the HTTP client using both the service provider and HTTP client instance.
    /// The HTTP client is configured to use HTTP/2 by default with a fallback policy.
    /// Outside the browser, the primary handler accepts compressed responses (<see cref="DecompressionMethods.All"/>),
    /// so the server can compress JSON responses. In the browser, the fetch API handles compression itself.
    /// To detect when a new version of the application is deployed, chain <see cref="AddApplicationVersionHandler"/> on the returned builder.
    /// </remarks>
    public static IHttpClientBuilder AddJsonDispatcher(this IServiceCollection services, Action<IServiceProvider, HttpClient> configureClient)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddJsonDispatcher();
        return services
            .AddHttpClient<JsonDispatcher>((sp, client) =>
            {
                // Set HTTP/2 by default
                client.DefaultRequestVersion = HttpVersion.Version20;
                client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;

                configureClient(sp, client);
            })
            .ConfigureAutomaticDecompression();
    }

    /// <summary>
    /// Adds the remote JSON dispatcher to the service collection with configuration for the HTTP client.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <param name="configureClient">The action to configure the HTTP client.</param>
    /// <returns>The <see cref="IHttpClientBuilder"/> for further configuration of the HTTP client.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="services"/> is <c>null</c>.</exception>
    /// <remarks>
    /// This overload allows configuration of the HTTP client using the HTTP client instance only.
    /// The HTTP client is configured to use HTTP/2 by default with a fallback policy.
    /// Outside the browser, the primary handler accepts compressed responses (<see cref="DecompressionMethods.All"/>),
    /// so the server can compress JSON responses. In the browser, the fetch API handles compression itself.
    /// To detect when a new version of the application is deployed, chain <see cref="AddApplicationVersionHandler"/> on the returned builder.
    /// </remarks>
    public static IHttpClientBuilder AddJsonDispatcher(this IServiceCollection services, Action<HttpClient> configureClient)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddJsonDispatcher();
        return services
            .AddHttpClient<JsonDispatcher>(client =>
            {
                // Set HTTP/2 by default
                client.DefaultRequestVersion = HttpVersion.Version20;
                client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;

                configureClient(client);
            })
            .ConfigureAutomaticDecompression();
    }

    /// <summary>
    /// Adds the remote JSON dispatcher to the service collection without HTTP client configuration.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> so that additional calls can be chained.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="services"/> is <c>null</c>.</exception>
    /// <remarks>
    /// <para>This method registers the remote JSON dispatcher without configuring the HTTP client.
    /// The client must register the <see cref="JsonDispatcher"/> with the correct <see cref="HttpClient"/> separately.</para>
    /// <para>Registered services include:</para>
    /// <list type="bullet">
    /// <item><description><see cref="IDispatcher"/> implementation (transient)</description></item>
    /// <item><description><see cref="IDispatcherDataService"/> implementation (transient)</description></item>
    /// <item><description>Model state management services (scoped)</description></item>
    /// </list>
    /// </remarks>
    public static IServiceCollection AddJsonDispatcher(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // up to client to register JsonDispatcher with correct HttpClient
        services.TryAddTransient<IDispatcher>(sp => sp.GetRequiredService<JsonDispatcher>());

        services.AddDispatcherServices();

        return services;
    }


    /// <summary>
    /// Adds the server dispatcher to the service collection.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> so that additional calls can be chained.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="services"/> is <c>null</c>.</exception>
    /// <remarks>
    /// <para>The server dispatcher uses the mediator pattern to dispatch commands and queries locally.</para>
    /// <para>Registered services include:</para>
    /// <list type="bullet">
    /// <item><description><see cref="IDispatcher"/> implementation (transient)</description></item>
    /// <item><description><see cref="IDispatcherDataService"/> implementation (transient)</description></item>
    /// <item><description>Model state management services (scoped)</description></item>
    /// </list>
    /// </remarks>
    public static IServiceCollection AddServerDispatcher(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddTransient<IDispatcher, ServerDispatcher>();

        services.AddDispatcherServices();

        return services;
    }


    /// <summary>
    /// Adds common dispatcher services to the service collection.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> so that additional calls can be chained.</returns>
    /// <remarks>
    /// <para>This method registers common services used by all dispatcher implementations.</para>
    /// <para>Registered services include:</para>
    /// <list type="bullet">
    /// <item><description><see cref="IDispatcherDataService"/> implementation (transient)</description></item>
    /// <item><description><see cref="ModelStateManager{TModel}"/> for model state management (scoped)</description></item>
    /// <item><description><see cref="ModelStateLoader{TModel, TKey}"/> for loading model state (scoped)</description></item>
    /// <item><description><see cref="ModelStateEditor{TModel, TKey, TUpdate}"/> for editing model state (scoped)</description></item>
    /// <item><description><see cref="ApplicationVersionMonitor"/> for detecting a new deployment of the application (singleton)</description></item>
    /// </list>
    /// </remarks>
    public static IServiceCollection AddDispatcherServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddTransient<IDispatcherDataService, DispatcherDataService>();

        // Model State Open Generic Registrations
        services.TryAdd(ServiceDescriptor.Scoped(typeof(ModelStateManager<>), typeof(ModelStateManager<>)));
        services.TryAdd(ServiceDescriptor.Scoped(typeof(ModelStateLoader<,>), typeof(ModelStateLoader<,>)));
        services.TryAdd(ServiceDescriptor.Scoped(typeof(ModelStateEditor<,,>), typeof(ModelStateEditor<,,>)));

        // registered for every dispatcher, so components can depend on it in any render mode
        services.AddApplicationVersionMonitor();

        return services;
    }

    /// <summary>
    /// Adds the <see cref="ApplicationVersionHandler"/> to the HTTP client, so the client detects when the server runs a
    /// different version of the application.
    /// </summary>
    /// <param name="builder">The <see cref="IHttpClientBuilder"/> to add the handler to.</param>
    /// <returns>The <see cref="IHttpClientBuilder"/> for further configuration of the HTTP client.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// The handler is opt in: <c>AddMessagePackDispatcher</c> and <c>AddJsonDispatcher</c> do not add it. Chain this method
    /// on the builder they return, on a dispatcher <see cref="HttpClient"/> registered separately, or on other clients that
    /// call the same server.
    /// </para>
    /// <para>
    /// The handler sends <see cref="Arbiter.CommandQuery.Options.EnvironmentOptions.ApplicationVersion"/> and reports the
    /// version the server returns to the <see cref="ApplicationVersionMonitor"/> singleton, which this method also registers.
    /// Without the handler the monitor is still registered, so components that depend on it resolve, but it never detects a
    /// mismatch.
    /// </para>
    /// <para>
    /// When the client and server are on different origins, the server CORS policy must allow
    /// <see cref="DispatcherConstants.ClientVersionHeader"/>, otherwise the browser rejects every request from this client.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code language="csharp">
    /// services
    ///     .AddMessagePackDispatcher(client => client.BaseAddress = new Uri(baseAddress))
    ///     .AddApplicationVersionHandler();
    /// </code>
    /// </example>
    public static IHttpClientBuilder AddApplicationVersionHandler(this IHttpClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddApplicationVersionMonitor();

        return builder.AddHttpMessageHandler<ApplicationVersionHandler>();
    }

    private static IServiceCollection AddApplicationVersionMonitor(this IServiceCollection services)
    {
        // the monitor reads the client version from EnvironmentOptions
        services.AddOptions();

        // singleton, IHttpClientFactory creates handlers in their own scope and a scoped monitor would not be shared
        services.TryAddSingleton<ApplicationVersionMonitor>();
        services.TryAddTransient<ApplicationVersionHandler>();

        return services;
    }

    private static IHttpClientBuilder ConfigureAutomaticDecompression(this IHttpClientBuilder builder)
    {
        // configure the existing primary handler instead of replacing it, so other handler settings still apply
        return builder.ConfigurePrimaryHttpMessageHandler((handler, _) =>
        {
            // the browser fetch API negotiates and decompresses responses itself, its handler does not support the setting
            if (OperatingSystem.IsBrowser() || OperatingSystem.IsWasi())
                return;

            switch (handler)
            {
                case SocketsHttpHandler socketsHandler:
                    socketsHandler.AutomaticDecompression = DecompressionMethods.All;
                    break;
                case HttpClientHandler clientHandler when clientHandler.SupportsAutomaticDecompression:
                    clientHandler.AutomaticDecompression = DecompressionMethods.All;
                    break;
            }
        });
    }
}

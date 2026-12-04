using System.Net;
using System.Text.Json;

using Arbiter.Dispatcher.Client;

using Microsoft.Extensions.DependencyInjection;

namespace Arbiter.Dispatcher.Client.Tests;

public class DispatcherClientExtensionsTests
{
    private static readonly Uri BaseAddress = new("https://localhost/");

    [Test]
    public void AddMessagePackDispatcherEnablesAutomaticDecompression()
    {
        var services = new ServiceCollection();
        services.AddMessagePackDispatcher(client => client.BaseAddress = BaseAddress);

        var decompression = GetAutomaticDecompression(services);

        decompression.Should().Be(DecompressionMethods.All);
    }

    [Test]
    public void AddMessagePackDispatcherWithServiceProviderEnablesAutomaticDecompression()
    {
        var services = new ServiceCollection();
        services.AddMessagePackDispatcher((_, client) => client.BaseAddress = BaseAddress);

        var decompression = GetAutomaticDecompression(services);

        decompression.Should().Be(DecompressionMethods.All);
    }

    [Test]
    public void AddMessagePackDispatcherHandlerConfigurationCanOverrideDecompression()
    {
        // configuration chained after AddMessagePackDispatcher runs later and wins
        var services = new ServiceCollection();
        services
            .AddMessagePackDispatcher(client => client.BaseAddress = BaseAddress)
            .ConfigurePrimaryHttpMessageHandler((handler, _) => SetAutomaticDecompression(handler, DecompressionMethods.GZip));

        var decompression = GetAutomaticDecompression(services);

        decompression.Should().Be(DecompressionMethods.GZip);
    }

    [Test]
    public void AddMessagePackDispatcherResolvesDispatcher()
    {
        var services = new ServiceCollection();
        services.AddMessagePackDispatcher(client => client.BaseAddress = BaseAddress);

        using var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        dispatcher.Should().BeOfType<MessagePackDispatcher>();
    }

    [Test]
    public void AddJsonDispatcherEnablesAutomaticDecompression()
    {
        var services = new ServiceCollection();
        services.AddJsonDispatcher(client => client.BaseAddress = BaseAddress);

        var decompression = GetAutomaticDecompression(services, nameof(JsonDispatcher));

        decompression.Should().Be(DecompressionMethods.All);
    }

    [Test]
    public void AddJsonDispatcherWithServiceProviderEnablesAutomaticDecompression()
    {
        var services = new ServiceCollection();
        services.AddJsonDispatcher((_, client) => client.BaseAddress = BaseAddress);

        var decompression = GetAutomaticDecompression(services, nameof(JsonDispatcher));

        decompression.Should().Be(DecompressionMethods.All);
    }

    [Test]
    public void AddJsonDispatcherHandlerConfigurationCanOverrideDecompression()
    {
        var services = new ServiceCollection();
        services
            .AddJsonDispatcher(client => client.BaseAddress = BaseAddress)
            .ConfigurePrimaryHttpMessageHandler((handler, _) => SetAutomaticDecompression(handler, DecompressionMethods.None));

        var decompression = GetAutomaticDecompression(services, nameof(JsonDispatcher));

        decompression.Should().Be(DecompressionMethods.None);
    }

    [Test]
    public void AddJsonDispatcherResolvesDispatcher()
    {
        // the application registers the JsonSerializerOptions that JsonDispatcher uses
        var services = new ServiceCollection();
        services.AddSingleton(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        services.AddJsonDispatcher(client => client.BaseAddress = BaseAddress);

        using var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        dispatcher.Should().BeOfType<JsonDispatcher>();
    }

    private static DecompressionMethods GetAutomaticDecompression(IServiceCollection services, string clientName = nameof(MessagePackDispatcher))
    {
        using var provider = services.BuildServiceProvider();

        // typed clients are named after the client type
        var factory = provider.GetRequiredService<IHttpMessageHandlerFactory>();
        HttpMessageHandler handler = factory.CreateHandler(clientName);

        // walk the delegating handlers down to the primary handler
        while (handler is DelegatingHandler { InnerHandler: { } inner })
            handler = inner;

        return handler switch
        {
            SocketsHttpHandler socketsHandler => socketsHandler.AutomaticDecompression,
            HttpClientHandler clientHandler => clientHandler.AutomaticDecompression,
            _ => throw new InvalidOperationException($"Unexpected primary handler {handler.GetType().Name}"),
        };
    }

    private static void SetAutomaticDecompression(HttpMessageHandler handler, DecompressionMethods methods)
    {
        switch (handler)
        {
            case SocketsHttpHandler socketsHandler:
                socketsHandler.AutomaticDecompression = methods;
                break;
            case HttpClientHandler clientHandler:
                clientHandler.AutomaticDecompression = methods;
                break;
        }
    }
}

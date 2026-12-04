using MessagePack;

using Microsoft.Extensions.DependencyInjection;

namespace Arbiter.CommandQuery.Tests;

public class MessagePackOptionsTests
{
    private static MessagePackSerializerOptions ResolveOptions(IServiceCollection services)
    {
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<MessagePackSerializerOptions>();
    }

    [Test]
    public void AddMessagePackOptionsRegistersDefaults()
    {
        var services = new ServiceCollection();
        services.AddMessagePackOptions();

        var options = ResolveOptions(services);

        options.Should().BeSameAs(MessagePackDefaults.DefaultSerializerOptions);
    }

    [Test]
    public void AddMessagePackOptionsRegistersConfiguredOptions()
    {
        var services = new ServiceCollection();
        services.AddMessagePackOptions(options => options with { MaxDepth = 64 });

        var options = ResolveOptions(services);

        options.MaxDepth.Should().Be(64);
        options.Resolver.Should().BeSameAs(MessagePackDefaults.DefaultFormatterResolver);

        // the shared defaults are not changed
        MessagePackDefaults.DefaultSerializerOptions.MaxDepth.Should().NotBe(64);
    }

    [Test]
    public void AddMessagePackOptionsConfigureReplacesEarlierDefaults()
    {
        // AddDispatcherService and AddMessagePackDispatcher register the defaults first
        var services = new ServiceCollection();
        services.AddMessagePackOptions();
        services.AddMessagePackOptions(options => options with { MaxDepth = 64 });

        var options = ResolveOptions(services);

        options.MaxDepth.Should().Be(64);
        services.Count(d => d.ServiceType == typeof(MessagePackSerializerOptions)).Should().Be(1);
    }

    [Test]
    public void AddMessagePackOptionsDefaultsDoNotReplaceConfiguredOptions()
    {
        var services = new ServiceCollection();
        services.AddMessagePackOptions(options => options with { MaxDepth = 64 });
        services.AddMessagePackOptions();

        var options = ResolveOptions(services);

        options.MaxDepth.Should().Be(64);
        services.Count(d => d.ServiceType == typeof(MessagePackSerializerOptions)).Should().Be(1);
    }

    [Test]
    public void AddMessagePackOptionsConfigureReturningNullThrows()
    {
        var services = new ServiceCollection();

        var act = () => services.AddMessagePackOptions(_ => null!);

        act.Should().Throw<InvalidOperationException>();
    }
}

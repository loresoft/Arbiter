using Arbiter.CommandQuery;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Arbiter.Dispatcher.Server.Tests;

public class DispatcherResponseCompressionTests
{
    private const string MessagePack = MessagePackDefaults.MessagePackContentType;

    private static ServiceProvider BuildProvider(Action<IServiceCollection> configure)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        configure(services);
        return services.BuildServiceProvider();
    }

    private static ResponseCompressionOptions GetOptions(ServiceProvider provider)
        => provider.GetRequiredService<IOptions<ResponseCompressionOptions>>().Value;

    // the same check the response compression middleware makes for a response
    private static bool ShouldCompress(ServiceProvider provider, string contentType)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.AcceptEncoding = "br, gzip";
        context.Response.ContentType = contentType;

        return provider.GetRequiredService<IResponseCompressionProvider>().ShouldCompressResponse(context);
    }

    [Test]
    public void MessagePackIsNotCompressedWithoutDispatcherService()
    {
        using var provider = BuildProvider(services => services.AddResponseCompression());

        ShouldCompress(provider, MessagePack).Should().BeFalse();
    }

    [Test]
    public void AddDispatcherServiceCompressesMessagePack()
    {
        using var provider = BuildProvider(services =>
        {
            services.AddResponseCompression();
            services.AddDispatcherService();
        });

        ShouldCompress(provider, MessagePack).Should().BeTrue();
    }

    [Test]
    public void AddDispatcherServiceKeepsDefaultMimeTypes()
    {
        using var provider = BuildProvider(services =>
        {
            services.AddResponseCompression();
            services.AddDispatcherService();
        });

        var mimeTypes = GetOptions(provider).MimeTypes;

        mimeTypes.Should().Contain(ResponseCompressionDefaults.MimeTypes);
        mimeTypes.Should().Contain(MessagePack);

        ShouldCompress(provider, "application/json").Should().BeTrue();
    }

    [Test]
    public void AddDispatcherServiceKeepsConfiguredMimeTypes()
    {
        using var provider = BuildProvider(services =>
        {
            services.AddResponseCompression(options => options.MimeTypes = ["text/csv"]);
            services.AddDispatcherService();
        });

        GetOptions(provider).MimeTypes.Should().Equal("text/csv", MessagePack);

        ShouldCompress(provider, "text/csv").Should().BeTrue();
        ShouldCompress(provider, MessagePack).Should().BeTrue();
    }

    [Test]
    public void AddDispatcherServiceBeforeAddResponseCompression()
    {
        using var provider = BuildProvider(services =>
        {
            services.AddDispatcherService();
            services.AddResponseCompression(options => options.MimeTypes = ["text/csv"]);
        });

        GetOptions(provider).MimeTypes.Should().Equal("text/csv", MessagePack);
    }

    [Test]
    public void AddDispatcherServiceDoesNotDuplicateMessagePack()
    {
        using var provider = BuildProvider(services =>
        {
            services.AddResponseCompression(options => options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Append(MessagePack));
            services.AddDispatcherService();
            services.AddDispatcherService();
        });

        GetOptions(provider).MimeTypes.Count(m => m == MessagePack).Should().Be(1);
    }

    [Test]
    public void ExcludedMimeTypesOptsOut()
    {
        using var provider = BuildProvider(services =>
        {
            services.AddResponseCompression(options => options.ExcludedMimeTypes = [MessagePack]);
            services.AddDispatcherService();
        });

        ShouldCompress(provider, MessagePack).Should().BeFalse();
        ShouldCompress(provider, "application/json").Should().BeTrue();
    }
}

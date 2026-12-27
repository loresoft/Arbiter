using System.Net;

using Arbiter.CommandQuery.Options;
using Arbiter.Dispatcher.Client;
using Arbiter.Mediation;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Arbiter.Dispatcher.Client.Tests;

public class ApplicationVersionTests
{
    private static readonly Uri BaseAddress = new("https://localhost/");

    private static ApplicationVersionMonitor CreateMonitor(string? clientVersion)
        => new(Options.Create(new EnvironmentOptions { ApplicationVersion = clientVersion }));

    [Test]
    public void SameServerVersionIsNotMismatch()
    {
        var monitor = CreateMonitor("1.0.0");
        var raised = 0;
        monitor.MismatchDetected += (_, _) => raised++;

        monitor.ReportServerVersion("1.0.0");

        monitor.IsMismatch.Should().BeFalse();
        monitor.ServerVersion.Should().BeNull();
        raised.Should().Be(0);
    }

    [Test]
    public void DifferentServerVersionIsMismatch()
    {
        var monitor = CreateMonitor("1.0.0");
        var raised = 0;
        monitor.MismatchDetected += (_, _) => raised++;

        monitor.ReportServerVersion("1.1.0");

        monitor.IsMismatch.Should().BeTrue();
        monitor.ClientVersion.Should().Be("1.0.0");
        monitor.ServerVersion.Should().Be("1.1.0");
        raised.Should().Be(1);
    }

    [Test]
    public void RepeatedServerVersionRaisesOnce()
    {
        var monitor = CreateMonitor("1.0.0");
        var raised = 0;
        monitor.MismatchDetected += (_, _) => raised++;

        monitor.ReportServerVersion("1.1.0");
        monitor.ReportServerVersion("1.1.0");

        raised.Should().Be(1);
    }

    [Test]
    public void NewerServerVersionRaisesAgain()
    {
        var monitor = CreateMonitor("1.0.0");
        var raised = 0;
        monitor.MismatchDetected += (_, _) => raised++;

        monitor.ReportServerVersion("1.1.0");
        monitor.ReportServerVersion("1.2.0");

        monitor.ServerVersion.Should().Be("1.2.0");
        raised.Should().Be(2);
    }

    [Test]
    public void MismatchStaysWhenServerReportsClientVersionAgain()
    {
        // a rolling deployment can briefly route requests to an instance that runs the previous version
        var monitor = CreateMonitor("1.0.0");

        monitor.ReportServerVersion("1.1.0");
        monitor.ReportServerVersion("1.0.0");

        monitor.IsMismatch.Should().BeTrue();
        monitor.ServerVersion.Should().Be("1.1.0");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    public void UnknownServerVersionIsIgnored(string? serverVersion)
    {
        var monitor = CreateMonitor("1.0.0");

        monitor.ReportServerVersion(serverVersion);

        monitor.IsMismatch.Should().BeFalse();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    public void UnknownClientVersionNeverMismatches(string? clientVersion)
    {
        var monitor = CreateMonitor(clientVersion);

        monitor.ReportServerVersion("1.1.0");

        monitor.IsMismatch.Should().BeFalse();
    }

    [Test]
    public void DerivedMonitorCanRelaxTheComparison()
    {
        var monitor = new IgnoreBuildMetadataMonitor(Options.Create(new EnvironmentOptions { ApplicationVersion = "1.0.0+abc" }));

        monitor.ReportServerVersion("1.0.0+def");
        monitor.IsMismatch.Should().BeFalse();

        monitor.ReportServerVersion("1.1.0+def");
        monitor.IsMismatch.Should().BeTrue();
    }

    [Test]
    public async Task HandlerSendsClientVersion()
    {
        var monitor = CreateMonitor("1.0.0");
        var primary = new StubHandler(HttpStatusCode.OK, serverVersion: null);
        using var invoker = CreateInvoker(monitor, primary);

        using var request = new HttpRequestMessage(HttpMethod.Post, BaseAddress);
        using var response = await invoker.SendAsync(request, CancellationToken.None);

        primary.ClientVersion.Should().Be("1.0.0");
    }

    [Test]
    [Arguments("1.0.0é")]
    [Arguments("1.0.0\r\nX-Injected: value")]
    public async Task HandlerDoesNotSendInvalidClientVersion(string clientVersion)
    {
        var monitor = CreateMonitor(clientVersion);
        var primary = new StubHandler(HttpStatusCode.OK, serverVersion: null);
        using var invoker = CreateInvoker(monitor, primary);

        using var request = new HttpRequestMessage(HttpMethod.Post, BaseAddress);
        using var response = await invoker.SendAsync(request, CancellationToken.None);

        primary.ClientVersion.Should().BeNull();
    }

    [Test]
    [Arguments(HttpStatusCode.OK)]
    [Arguments(HttpStatusCode.BadRequest)]
    [Arguments(HttpStatusCode.InternalServerError)]
    public async Task HandlerReportsServerVersion(HttpStatusCode statusCode)
    {
        var monitor = CreateMonitor("1.0.0");
        var primary = new StubHandler(statusCode, serverVersion: "1.1.0");
        using var invoker = CreateInvoker(monitor, primary);

        using var request = new HttpRequestMessage(HttpMethod.Post, BaseAddress);
        using var response = await invoker.SendAsync(request, CancellationToken.None);

        monitor.IsMismatch.Should().BeTrue();
        monitor.ServerVersion.Should().Be("1.1.0");
    }

    [Test]
    public void AddMessagePackDispatcherDoesNotAddApplicationVersionHandler()
    {
        // opt in, the handler adds a header the server CORS policy must allow
        var services = new ServiceCollection();
        services.AddMessagePackDispatcher(client => client.BaseAddress = BaseAddress);

        HasApplicationVersionHandler(services, nameof(MessagePackDispatcher)).Should().BeFalse();
    }

    [Test]
    public void AddJsonDispatcherDoesNotAddApplicationVersionHandler()
    {
        var services = new ServiceCollection();
        services.AddJsonDispatcher((_, client) => client.BaseAddress = BaseAddress);

        HasApplicationVersionHandler(services, nameof(JsonDispatcher)).Should().BeFalse();
    }

    [Test]
    public void AddMessagePackDispatcherOptsInToApplicationVersionHandler()
    {
        var services = new ServiceCollection();
        services
            .AddMessagePackDispatcher(client => client.BaseAddress = BaseAddress)
            .AddApplicationVersionHandler();

        HasApplicationVersionHandler(services, nameof(MessagePackDispatcher)).Should().BeTrue();
    }

    [Test]
    public void AddJsonDispatcherOptsInToApplicationVersionHandler()
    {
        var services = new ServiceCollection();
        services
            .AddJsonDispatcher((_, client) => client.BaseAddress = BaseAddress)
            .AddApplicationVersionHandler();

        HasApplicationVersionHandler(services, nameof(JsonDispatcher)).Should().BeTrue();
    }

    [Test]
    public void AddApplicationVersionHandlerAddsHandlerToOtherClients()
    {
        var services = new ServiceCollection();
        services
            .AddHttpClient("Reports", client => client.BaseAddress = BaseAddress)
            .AddApplicationVersionHandler();

        HasApplicationVersionHandler(services, "Reports").Should().BeTrue();
    }

    [Test]
    public void AddServerDispatcherRegistersMonitor()
    {
        // components depend on the monitor in every render mode
        var services = new ServiceCollection();
        services.AddServerDispatcher();

        using var provider = services.BuildServiceProvider();

        provider.GetService<ApplicationVersionMonitor>().Should().NotBeNull();
    }

    [Test]
    public async Task FailedDispatchDetectsMismatch()
    {
        // a request type removed in the new deployment fails, the response still carries the new version
        var primary = new StubHandler(HttpStatusCode.BadRequest, serverVersion: "1.1.0");

        var services = new ServiceCollection();
        services.Configure<EnvironmentOptions>(options => options.ApplicationVersion = "1.0.0");
        services
            .AddMessagePackDispatcher(client => client.BaseAddress = BaseAddress)
            .AddApplicationVersionHandler()
            .ConfigurePrimaryHttpMessageHandler(() => primary);

        await using var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();
        var monitor = provider.GetRequiredService<ApplicationVersionMonitor>();

        var send = async () => await dispatcher.Send(new PingRequest());

        await send.Should().ThrowAsync<HttpRequestException>();
        primary.ClientVersion.Should().Be("1.0.0");
        monitor.IsMismatch.Should().BeTrue();
        monitor.ServerVersion.Should().Be("1.1.0");
    }

    private static HttpMessageInvoker CreateInvoker(ApplicationVersionMonitor monitor, HttpMessageHandler primary)
        => new(new ApplicationVersionHandler(monitor) { InnerHandler = primary });

    private static bool HasApplicationVersionHandler(IServiceCollection services, string clientName)
    {
        using var provider = services.BuildServiceProvider();

        var factory = provider.GetRequiredService<IHttpMessageHandlerFactory>();
        HttpMessageHandler? handler = factory.CreateHandler(clientName);

        // walk the delegating handlers down to the primary handler
        while (handler is DelegatingHandler delegating)
        {
            if (delegating is ApplicationVersionHandler)
                return true;

            handler = delegating.InnerHandler;
        }

        return false;
    }

    public sealed class PingRequest : IRequest<string>;

    private sealed class IgnoreBuildMetadataMonitor(IOptions<EnvironmentOptions> options) : ApplicationVersionMonitor(options)
    {
        protected override bool IsCompatible(string clientVersion, string serverVersion)
            => string.Equals(clientVersion.Split('+')[0], serverVersion.Split('+')[0], StringComparison.Ordinal);
    }

    private sealed class StubHandler(HttpStatusCode statusCode, string? serverVersion) : HttpMessageHandler
    {
        public string? ClientVersion { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Headers.TryGetValues(DispatcherConstants.ClientVersionHeader, out var values))
                ClientVersion = values.FirstOrDefault();

            var response = new HttpResponseMessage(statusCode) { RequestMessage = request };
            if (serverVersion != null)
                response.Headers.TryAddWithoutValidation(DispatcherConstants.ServerVersionHeader, serverVersion);

            return Task.FromResult(response);
        }
    }
}

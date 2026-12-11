using System.Net;
using System.Text.Json;

using Arbiter.Mediation;

using Microsoft.Extensions.DependencyInjection;

namespace Arbiter.Dispatcher.Client.Tests;

public class RemoteDispatcherTests
{
    private static readonly Uri BaseAddress = new("https://localhost/");

    [Test]
    [Arguments(nameof(JsonDispatcher))]
    [Arguments(nameof(MessagePackDispatcher))]
    public async Task SendMarksRequestAsScriptRequest(string dispatcherName)
    {
        var primary = new CaptureHandler();
        var services = new ServiceCollection();
        services.AddSingleton(JsonSerializerOptions.Web);

        var clientBuilder = dispatcherName == nameof(JsonDispatcher)
            ? services.AddJsonDispatcher((_, client) => client.BaseAddress = BaseAddress)
            : services.AddMessagePackDispatcher(client => client.BaseAddress = BaseAddress);

        clientBuilder.ConfigurePrimaryHttpMessageHandler(() => primary);

        await using var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IDispatcher>();

        await dispatcher.Send(new PingRequest());

        primary.RequestedWith.Should().Be(DispatcherConstants.RequestedWithValue);
    }

    public sealed class PingRequest : IRequest<string>;

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public string? RequestedWith { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Headers.TryGetValues(DispatcherConstants.RequestedWithHeader, out var values))
                RequestedWith = values.FirstOrDefault();

            var response = new HttpResponseMessage(HttpStatusCode.NoContent) { RequestMessage = request };
            return Task.FromResult(response);
        }
    }
}

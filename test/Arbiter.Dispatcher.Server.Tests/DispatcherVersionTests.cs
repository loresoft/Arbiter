using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

using Arbiter.CommandQuery;
using Arbiter.Mediation;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

using static Arbiter.Dispatcher.Server.Tests.DispatcherEndpointTests;

namespace Arbiter.Dispatcher.Server.Tests;

public class DispatcherVersionTests
{
    private const string Json = "application/json";

    // runs the mapped dispatcher endpoint for one JSON request and returns the context to inspect the response
    private static async Task<HttpContext> Send(
        string requestTypeName,
        string? serverVersion,
        string? clientVersion = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddMediator();
        builder.Services.AddTransient<IRequestHandler<PingRequest, string>, PingHandler>();
        builder.Services.AddEnvironmentOptions(options => options.ApplicationVersion = serverVersion);
        builder.Services.AddDispatcherService();

        await using var app = builder.Build();
        app.MapDispatcherService();

        var endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == DispatcherConstants.DispatcherEndpoint);

        await using var scope = app.Services.CreateAsyncScope();

        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Method = HttpMethods.Post;
        context.Request.ContentType = Json;
        context.Request.Headers[DispatcherConstants.RequestTypeHeader] = requestTypeName;
        context.Request.Body = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new PingRequest { Message = "hello" }));

        if (clientVersion != null)
            context.Request.Headers[DispatcherConstants.ClientVersionHeader] = clientVersion;

        context.Response.Body = new MemoryStream();

        await endpoint.RequestDelegate!(context);

        return context;
    }

    [Test]
    public async Task ServerVersionIsReturnedOnSuccess()
    {
        var context = await Send(typeof(PingRequest).AssemblyQualifiedName!, serverVersion: "1.2.3+abc123");

        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        context.Response.Headers[DispatcherConstants.ServerVersionHeader].ToString().Should().Be("1.2.3+abc123");
    }

    [Test]
    public async Task ServerVersionIsReturnedOnBadRequest()
    {
        // a client from a previous deployment can send a request type the server no longer has
        var context = await Send("Tracker.Removed.Request, Tracker.Removed", serverVersion: "1.2.3");

        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        context.Response.Headers[DispatcherConstants.ServerVersionHeader].ToString().Should().Be("1.2.3");
    }

    [Test]
    [Arguments("")]
    [Arguments("1.2.3é")]
    [Arguments("1.2.3\r\nX-Injected: value")]
    public async Task InvalidServerVersionIsNotReturned(string serverVersion)
    {
        var context = await Send(typeof(PingRequest).AssemblyQualifiedName!, serverVersion);

        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        context.Response.Headers.ContainsKey(DispatcherConstants.ServerVersionHeader).Should().BeFalse();
    }

    [Test]
    public async Task OverLengthServerVersionIsNotReturned()
    {
        var context = await Send(typeof(PingRequest).AssemblyQualifiedName!, new string('1', 129));

        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        context.Response.Headers.ContainsKey(DispatcherConstants.ServerVersionHeader).Should().BeFalse();
    }

    [Test]
    public async Task ClientVersionIsAddedToTelemetry()
    {
        // tests run in parallel, a unique version finds the activity of this request
        var clientVersion = $"1.0.0-{Guid.NewGuid():N}";
        var activities = CaptureActivities(out var listener);

        using (listener)
            await Send(typeof(PingRequest).AssemblyQualifiedName!, serverVersion: "2.0.0", clientVersion);

        activities
            .Should()
            .Contain(activity => Equals(activity.GetTagItem(DispatcherTelemetry.ClientVersionTag), clientVersion));
    }

    [Test]
    public async Task InvalidClientVersionIsNotAddedToTelemetry()
    {
        var clientVersion = $"1.0.0-é-{Guid.NewGuid():N}";
        var activities = CaptureActivities(out var listener);

        using (listener)
            await Send(typeof(PingRequest).AssemblyQualifiedName!, serverVersion: "2.0.0", clientVersion);

        activities
            .Should()
            .NotContain(activity => Equals(activity.GetTagItem(DispatcherTelemetry.ClientVersionTag), clientVersion));
    }

    private static ConcurrentBag<Activity> CaptureActivities(out ActivityListener listener)
    {
        var activities = new ConcurrentBag<Activity>();

        listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == DispatcherTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activities.Add,
        };

        ActivitySource.AddActivityListener(listener);

        return activities;
    }
}

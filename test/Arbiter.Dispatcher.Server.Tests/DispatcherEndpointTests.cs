using System.Text;
using System.Text.Json;

using Arbiter.CommandQuery;
using Arbiter.Mediation;

using MessagePack;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Arbiter.Dispatcher.Server.Tests;

public class DispatcherEndpointTests
{
    private const string Json = "application/json";
    private const string MessagePack = MessagePackDefaults.MessagePackContentType;

    private static byte[] Serialize(string contentType, object value)
        => contentType == Json
            ? JsonSerializer.SerializeToUtf8Bytes(value, value.GetType())
            : MessagePackSerializer.Serialize(value.GetType(), value, MessagePackDefaults.DefaultSerializerOptions);

    // runs the mapped dispatcher endpoint for one request
    private static async Task<(int StatusCode, byte[] Body)> Send(string requestTypeName, string contentType, byte[] body)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddMediator();
        builder.Services.AddTransient<IRequestHandler<PingRequest, string>, PingHandler>();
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
        context.Request.ContentType = contentType;
        context.Request.Headers[DispatcherConstants.RequestTypeHeader] = requestTypeName;
        context.Request.Body = new MemoryStream(body);

        using var responseBody = new MemoryStream();
        context.Response.Body = responseBody;

        await endpoint.RequestDelegate!(context);

        return (context.Response.StatusCode, responseBody.ToArray());
    }

    [Test]
    [Arguments(Json)]
    [Arguments(MessagePack)]
    public async Task RequestIsDispatched(string contentType)
    {
        var body = Serialize(contentType, new PingRequest { Message = "hello" });

        var (statusCode, response) = await Send(typeof(PingRequest).AssemblyQualifiedName!, contentType, body);

        statusCode.Should().Be(StatusCodes.Status200OK);

        var result = contentType == Json
            ? JsonSerializer.Deserialize<string>(response)
            : MessagePackSerializer.Deserialize<string>(response, MessagePackDefaults.DefaultSerializerOptions);

        result.Should().Be("pong hello");
    }

    [Test]
    [Arguments(Json)]
    [Arguments(MessagePack)]
    public async Task NonRequestTypeIsRejectedBeforeItIsCreated(string contentType)
    {
        // a body that would bind to Canary, written without creating one
        var body = Serialize(contentType, new Dictionary<string, string> { ["Value"] = "value" });
        var created = Canary.Created;

        var (statusCode, response) = await Send(typeof(Canary).AssemblyQualifiedName!, contentType, body);

        Canary.Created.Should().Be(created);
        statusCode.Should().Be(StatusCodes.Status400BadRequest);

        if (contentType == Json)
            Encoding.UTF8.GetString(response).Should().Contain("Unsupported request type");
    }

    [Test]
    public async Task RequestWithRefusedObjectValueIsBadRequest()
    {
        // the request type is valid, a value in an object member names a type the MessagePack type rules refuse
        var body = Serialize(MessagePack, new PingRequest { Message = "hello", Value = new StringBuilder("value") });

        var (statusCode, response) = await Send(typeof(PingRequest).AssemblyQualifiedName!, MessagePack, body);

        statusCode.Should().Be(StatusCodes.Status400BadRequest);

        var problem = MessagePackSerializer.Deserialize<Arbiter.CommandQuery.Models.ProblemDetails>(response, MessagePackDefaults.DefaultSerializerOptions);
        problem.Detail.Should().Contain("is not allowed");
    }

    [Test]
    [Arguments(typeof(AbstractRequest))]
    [Arguments(typeof(IRequest<string>))]
    [Arguments(typeof(GenericRequest<>))]
    public async Task NonConcreteRequestTypeIsRejected(Type requestType)
    {
        var (statusCode, _) = await Send(requestType.AssemblyQualifiedName!, Json, "{}"u8.ToArray());

        statusCode.Should().Be(StatusCodes.Status400BadRequest);
    }

    public sealed class PingRequest : IRequest<string>
    {
        public string? Message { get; set; }

        public object? Value { get; set; }
    }

    public sealed class PingHandler : IRequestHandler<PingRequest, string>
    {
        public ValueTask<string?> Handle(PingRequest request, CancellationToken cancellationToken = default)
            => ValueTask.FromResult<string?>($"pong {request.Message}");
    }

    public abstract class AbstractRequest : IRequest<string>;

    public sealed class GenericRequest<T> : IRequest<T>;

    // not a request, counts every instance the server creates
    public sealed class Canary
    {
        private static int _created;

        public Canary() => Interlocked.Increment(ref _created);

        public static int Created => Volatile.Read(ref _created);

        public string? Value { get; set; }
    }
}

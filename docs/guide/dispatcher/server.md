---
title: Dispatcher Server
description: Configuring the Arbiter Dispatcher server-side endpoint for receiving and processing Blazor WASM dispatcher requests
---

# Dispatcher Server

The `Arbiter.Dispatcher.Server` package provides the server-side infrastructure for receiving and processing dispatcher requests sent by Blazor WebAssembly clients. It exposes a single HTTP endpoint that accepts both JSON and MessagePack payloads and routes them through the mediator pipeline.

## Overview

The `DispatcherEndpoint` class handles incoming `POST /api/dispatcher/send` requests. It:

- Reads the `X-Message-Request-Type` header to determine the CLR type to deserialize
- Deserializes the request body using either JSON (`application/json`) or MessagePack (`application/x-msgpack`)
- Applies the current `ClaimsPrincipal` to any request that implements `IRequestPrincipal`
- Forwards the deserialized request to `IMediator`
- Returns the response serialized in the same format as the request

## Installation

```powershell
Install-Package Arbiter.Dispatcher.Server
```

OR

```shell
dotnet add package Arbiter.Dispatcher.Server
```

## Service registration

Register the `DispatcherEndpoint` singleton and MessagePack serializer options using the `AddDispatcherService` extension method:

```csharp
builder.Services.AddDispatcherService();
```

## Endpoint mapping

Map the `/api/dispatcher/send` route using `MapDispatcherService`. Apply authorization policies using standard ASP.NET Core endpoint conventions:

```csharp
// Returns IEndpointConventionBuilder for further customization
app.MapDispatcherService().RequireAuthorization();
```

This maps a single `POST /api/dispatcher/send` endpoint that accepts both JSON and MessagePack bodies.

### Complete `Program.cs` example

The following example is adapted from `samples/EntityFramework/src/Tracker.Web/Program.cs`:

```csharp
using Arbiter.CommandQuery.Endpoints;
using Arbiter.Dispatcher.Server;
using Arbiter.Server;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

// Register entity command/query endpoints
builder.Services.AddEndpointRoutes();

// Register the DispatcherEndpoint and MessagePack serializer options
builder.Services.AddDispatcherService();

// Configure JSON serializer options for domain types
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.AddDomainOptions());

var app = builder.Build();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Client.Routes).Assembly);

// Map REST endpoints for entity operations
app.MapEndpointRoutes();

// Map the dispatcher endpoint and require authorization
app.MapDispatcherService().RequireAuthorization();

app.Run();
```

## Request type header

Because the dispatcher endpoint accepts requests for any registered handler type, the server needs to know which CLR type to deserialize the request body into. The client sets the `X-Message-Request-Type` HTTP header to the assembly-qualified type name of the request before posting:

```text
X-Message-Request-Type: Arbiter.CommandQuery.Queries.EntityIdentifierQuery`2[[System.Int32, ...],[Tracker.Domain.UserReadModel, ...]], Arbiter.CommandQuery
```

The server resolves this value using `Type.GetType(requestTypeName)`. If the header is missing, empty, references an unknown type, or names a type that is not a concrete `IRequest`, the endpoint returns HTTP 400 with a Problem Details body. The type is checked before the body is read, so a client cannot make the server create an arbitrary type.

> **Note:** The `X-Message-Request-Type` header is set automatically by `JsonDispatcher` and `MessagePackDispatcher`. Application code does not need to set it manually. See [Client](client.md) for details.

## Application version headers

The endpoint returns `EnvironmentOptions.ApplicationVersion` in the `X-Server-Version` header of every response, including Problem Details error responses. A WebAssembly client compares it with its own version to detect that a new version of the application was deployed while the browser stayed open. See [Detecting a new deployment](client.md#detecting-a-new-deployment).

```text
X-Server-Version: 1.4.2+5f3c9a1
```

The version defaults to the informational version of the entry assembly. Call `AddEnvironmentOptions` (or `AddCommandQuery`) to set it from the root level `ApplicationVersion` configuration key or in code:

```csharp
builder.Services.AddEnvironmentOptions(options => options.ApplicationVersion = ThisAssembly.InformationalVersion);
```

A version longer than 128 characters, or with control or non-ASCII characters, is not sent, and a warning is logged when the endpoint is created.

A client that opts in with `AddApplicationVersionHandler()` sends its own version in the `X-Client-Version` header. The endpoint adds it to the dispatcher activity as the `dispatch.client_version` tag, so traces show how many clients still run a previous deployment. The value is client input: a value that is not a valid version is ignored.

## Serialization formats

The endpoint selects a format based on the `Content-Type` header of the incoming request:

| Content-Type | Format | Client dispatcher |
| :--- | :--- | :--- |
| `application/json` | JSON (System.Text.Json) | `JsonDispatcher` |
| `application/x-msgpack` | MessagePack (MessagePack-CSharp) | `MessagePackDispatcher` |

When no `Content-Type` header is present the endpoint defaults to JSON.

### MessagePack response type header

For MessagePack responses the server also writes the `X-Message-Response-Type` header containing the portable type name of the response object. The `MessagePackDispatcher` client reads this header when deserializing error responses (Problem Details).

## Security

### Authorization

Apply authorization policies on the endpoint convention builder returned by `MapDispatcherService()`:

```csharp
// Require any authenticated user
app.MapDispatcherService().RequireAuthorization();

// Require a specific policy
app.MapDispatcherService().RequireAuthorization("RequireAdminRole");
```

The endpoint authorizes each request by its request type, after the `X-Message-Request-Type` header is resolved and before the body is read. The route authorization, the `FallbackPolicy`, and the authorization declared on the request type are combined into one policy, the same way the ASP.NET Core authorization middleware combines them. The middleware still authenticates the user; a failed check returns the same challenge (401) or forbid (403) response through `IAuthorizationMiddlewareResultHandler`, with a Problem Details body in the format of the request so the client throws an `HttpRequestException` with the status code and message. When the authentication handler or result handler writes its own response, the response is returned unchanged. Cookie authentication redirects to the login page, except for a request with `X-Requested-With: XMLHttpRequest`, which `JsonDispatcher` and `MessagePackDispatcher` send, so the dispatcher client gets the 401 or 403 response. A request whose type cannot be resolved gets the route authorization before the 400 response.

### Anonymous requests

An application with both anonymous and secured pages, such as an anonymous purchase form in an authenticated site, can allow anonymous users to send specific request types while the route requires authorization for everything else.

Annotate the request type with `[AllowAnonymous]`:

```csharp
using Microsoft.AspNetCore.Authorization;

[AllowAnonymous]
public sealed class PurchaseCommand : IRequest<PurchaseResult>
{
    public string? ProductId { get; set; }
    public int Quantity { get; set; }
    public string? Email { get; set; }
}
```

```csharp
// Every other request type still requires an authenticated user
app.MapDispatcherService().RequireAuthorization();
```

The attribute is from the `Microsoft.AspNetCore.Authorization` package, which Blazor WebAssembly projects already reference; a shared class library needs a package reference to it. The attribute is inherited, so a request type derived from an anonymous request type is also anonymous. Generic request types, such as the entity commands, cannot be annotated per entity; use a dedicated request type for anonymous operations.

Request types can also declare additional requirements with `[Authorize]`, which are combined with the route authorization:

```csharp
[Authorize(Roles = "Administrator")]
public sealed class RefundCommand : IRequest<RefundResult> { /* ... */ }
```

Notes:

- `[AllowAnonymous]` on the request type takes precedence over `[Authorize]` on the same type, and `AllowAnonymous()` on the route allows every request type.
- An anonymous request is dispatched with the current user, which is unauthenticated for an anonymous visitor. Handlers, validators and pipeline behaviors for an anonymous request type must not rely on an authenticated principal, such as for audit fields or tenant resolution, and must validate all input, since anyone can send the request.
- A signed in user sending an anonymous request type is still authenticated, so `IRequestPrincipal` requests receive the user.
- In Server Interactive render mode, `ServerDispatcher` calls the mediator in process without this endpoint; the anonymous page itself must allow anonymous access.
- On the WebAssembly client, the `HttpClient` used by the dispatcher must be able to send requests without a signed in user. Cookie authentication works as is; a message handler that requires an access token, such as `AuthorizationMessageHandler`, throws for anonymous users.

### Types in `object` members

A MessagePack value in an `object`, interface or abstract member, such as `EntityFilter.Value`, carries its type name, and the server creates that type. Only these types are created:

- primitives, `string`, `decimal`, `Guid`, date and time types, and enums
- arrays, `Nullable<T>` and framework collections, such as `List<T>` and `Dictionary<TKey, TValue>`, of allowed types
- types annotated with `[MessagePackObject]`
- types declared in an assembly that references Arbiter.CommandQuery, the application's own models

Any other type fails with `Deserialization of type '...' is not allowed` and HTTP 400. Allow more types with `MessagePackDefaults.CreateFormatterFactory`, on both the client and the server:

```csharp
services.AddMessagePackOptions(options => options with
{
    Resolver = new MessagePackFormatterResolver(MessagePackDefaults.CreateFormatterFactory(type => type == typeof(Instant)))
    {
        ValidateNullableAnnotations = false,
        ValidateRequiredMembers = false,
    },
});
```

### Principal injection

Requests that implement `IRequestPrincipal` automatically receive the current `ClaimsPrincipal` from the HTTP context. This means server-side handler logic—audit field population, tenant filtering, soft-delete visibility—behaves identically to a direct mediator call from a controller or minimal API endpoint.

### Antiforgery

The `DispatcherEndpoint` does not apply antiforgery validation by default. If your application requires antiforgery protection, enable the standard ASP.NET Core antiforgery middleware and call `UseAntiforgery()` before the dispatcher endpoint is mapped:

```csharp
builder.Services.AddAntiforgery();

// ...

app.UseAntiforgery();
app.MapDispatcherService().RequireAuthorization();
```

## Error handling

All errors are returned as RFC 7807 Problem Details responses. The format (JSON or MessagePack) matches the `Content-Type` of the original request.

| Scenario | HTTP status | Detail |
| :--- | :--- | :--- |
| Missing `X-Message-Request-Type` header | 400 | `"Missing X-Message-Request-Type header"` |
| User is not authenticated for the request type | 401 (challenge) | `"Authentication is required to send the request."` |
| User is not authorized for the request type | 403 (forbid) | `"The user is not authorized to send the request."` |
| Unknown type name in header | 400 | `"Unable to resolve request type: <name>"` |
| Type in header is not a concrete `IRequest` | 400 | `"Unsupported request type: <name>"` |
| Deserialization failure | 400 | `"Failed to deserialize request of type: <name>"` |
| Type in an `object` member is not allowed | 400 | `"Deserialization of type '<name>' is not allowed. ..."` |
| `DomainException` in handler | Configured status code | Exception message |
| Unhandled exception | 500 | Exception message |

## Performance considerations

### MessagePack vs JSON

MessagePack serialization produces smaller payloads and faster serialize/deserialize times compared to JSON. For applications with high request volumes or large response payloads, prefer `MessagePackDispatcher` on the client side.

### HTTP/2

Both `JsonDispatcher` and `MessagePackDispatcher` prefer HTTP/2 by default (`HttpVersion.Version20` with `RequestVersionOrLower`). Ensure the server is configured to accept HTTP/2 (the default in Kestrel). HTTP/2 multiplexing reduces latency for concurrent dispatcher calls.

### Response compression

MessagePack payloads are not compressed by the serializer. MessagePack v4 moved LZ4 and Zstandard compression to native libraries that have no prebuilt WebAssembly build, and the .NET Zstandard codec is not supported in the browser. Use HTTP response compression instead.

Both ends are set up for it:

- `AddDispatcherService` adds `application/x-msgpack` to `ResponseCompressionOptions.MimeTypes`. The default and configured MIME types are kept, and the order of `AddDispatcherService` and `AddResponseCompression` does not matter.
- In the browser, the fetch API asks for compressed responses and decompresses them, with no code in the WASM client.
- Outside the browser, `AddMessagePackDispatcher` and `AddJsonDispatcher` set `AutomaticDecompression` on the HTTP client's primary handler.

The host enables the middleware:

```csharp
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);
builder.Services.AddDispatcherService();

// ...

var app = builder.Build();

app.UseResponseCompression(); // before MapDispatcherService
```

Leave `Providers` empty to use the middleware's default providers, which include Zstandard on .NET 11 as well as Brotli and gzip. Adding a provider replaces the defaults. For a 500 row paged result, the response went from 54 KB to 3.6 KB with Zstandard, or 6.6 KB with Brotli.

Notes:

- Only responses are compressed. Browsers do not compress request bodies, dispatcher requests are usually small.
- `EnableForHttps` compresses responses over HTTPS. Compressing a response that contains both a secret and data an attacker controls can expose the secret through the compressed size (BREACH). Review this for your responses, see [Compression with HTTPS](https://learn.microsoft.com/aspnet/core/performance/response-compression#compression-with-https).
- To keep MessagePack responses uncompressed while compressing others, exclude the type; `ExcludedMimeTypes` takes precedence:

  ```csharp
  builder.Services.AddResponseCompression(options =>
  {
      options.EnableForHttps = true;
      options.ExcludedMimeTypes = [MessagePackDefaults.MessagePackContentType];
  });
  ```

- A client handler configured after `AddMessagePackDispatcher` or `AddJsonDispatcher` can change or turn off decompression:

  ```csharp
  services
      .AddMessagePackDispatcher((sp, client) => client.BaseAddress = new Uri("https://localhost:5001/"))
      .ConfigurePrimaryHttpMessageHandler((handler, _) => ((SocketsHttpHandler)handler).AutomaticDecompression = DecompressionMethods.None);
  ```

## Logging and diagnostics

The `DispatcherEndpoint` uses structured logging at the following levels:

| Level | Event |
| :--- | :--- |
| `Warning` | Missing or empty `X-Message-Request-Type` header |
| `Warning` | Unable to resolve request type from header value |
| `Warning` | `ApplicationVersion` is not a valid header value, so `X-Server-Version` is not sent |
| `Warning` | Failed to deserialize request body |
| `Information` | Request not authorized for the request type |
| `Error` | Unhandled exception during dispatch |

The `dispatch received` activity of the `Arbiter.Dispatcher` source is tagged with the request type (`dispatch.request_type`) and the user name (`enduser.name`). When a request type authenticates a scheme that the authentication middleware did not, the user name is updated and a `Dispatch authorized: {UserName}` logging scope is added. A request that is not authorized has the `Error` status and its response status code, such as `401` or `403`, in `error.type`.

Enable mediator tracing and metrics using OpenTelemetry to gain visibility into handler execution times and throughput:

```csharp
using Arbiter.Mediation;

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource(MediatorTelemetry.SourceName)
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
    )
    .WithMetrics(metrics => metrics
        .AddMeter(MediatorTelemetry.MeterName)
        .AddAspNetCoreInstrumentation()
    );
```

## End-to-end example — WASM mode

The following trace illustrates how a query flows from a Blazor WASM component through the dispatcher endpoint to an Entity Framework handler.

### Client (WASM)

```csharp
// IDispatcher injected into a component or service
var query = new EntityIdentifierQuery<int, UserReadModel>(principal, userId);

var user = await dispatcher.Send<EntityIdentifierQuery<int, UserReadModel>, UserReadModel>(
    query,
    cancellationToken);
```

### HTTP request

```text
POST /api/dispatcher/send HTTP/2
Content-Type: application/x-msgpack
X-Message-Request-Type: Arbiter.CommandQuery.Queries.EntityIdentifierQuery`2[[System.Int32,...],[Tracker.Domain.UserReadModel,...]], Arbiter.CommandQuery
X-Client-Version: 1.4.2+5f3c9a1

<MessagePack-encoded body>
```

### Server (`DispatcherEndpoint`)

1. Reads `X-Message-Request-Type` → resolves `EntityIdentifierQuery<int, UserReadModel>`
2. Deserializes MessagePack body → populates the query object
3. Applies `ClaimsPrincipal` → `query.Principal = httpContext.User`
4. Calls `IMediator.Send(query)` → routes to `EntityIdentifierQueryHandler`

### Handler

```csharp
// EntityIdentifierQueryHandler (registered via AddEntityQueries<TContext, TEntity, TKey, TReadModel>)
// Queries the database, applies tenant/soft-delete filters, maps to UserReadModel
// Returns UserReadModel? to the endpoint
```

### HTTP response

```text
HTTP/2 200 OK
Content-Type: application/x-msgpack
X-Message-Response-Type: Tracker.Domain.UserReadModel, Tracker.Shared
X-Server-Version: 1.4.2+5f3c9a1

<MessagePack-encoded body>
```

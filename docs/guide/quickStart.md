---
title: Quick Start
description: Mediator pattern and Command Query Responsibility Segregation (CQRS) implementation in .NET
---
# Quick Start

Mediator pattern and Command Query Responsibility Segregation (CQRS) implementation in .NET

| Library                                                                     | Package                                                                                                                                                                                  | Description                                                       |
| :-------------------------------------------------------------------------- | :--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | :---------------------------------------------------------------- |
| [Arbiter.Mediation](#arbitermediation)                                      | [![Arbiter.Mediation](https://img.shields.io/nuget/v/Arbiter.Mediation.svg)](https://www.nuget.org/packages/Arbiter.Mediation/)                                                          | Lightweight and extensible implementation of the Mediator pattern |
| [Arbiter.CommandQuery](#arbitercommandquery)                                | [![Arbiter.CommandQuery](https://img.shields.io/nuget/v/Arbiter.CommandQuery.svg)](https://www.nuget.org/packages/Arbiter.CommandQuery/)                                                 | Base package for Commands, Queries and Behaviors                  |
| [Arbiter.CommandQuery.EntityFramework](#arbitercommandqueryentityframework) | [![Arbiter.CommandQuery.EntityFramework](https://img.shields.io/nuget/v/Arbiter.CommandQuery.EntityFramework.svg)](https://www.nuget.org/packages/Arbiter.CommandQuery.EntityFramework/) | Entity Framework Core handlers for the base Commands and Queries  |
| [Arbiter.CommandQuery.MongoDB](#arbitercommandquerymongodb)                 | [![Arbiter.CommandQuery.MongoDB](https://img.shields.io/nuget/v/Arbiter.CommandQuery.MongoDB.svg)](https://www.nuget.org/packages/Arbiter.CommandQuery.MongoDB/)                         | Mongo DB handlers for the base Commands and Queries               |
| [Arbiter.Server](#arbiterserver)                                            | [![Arbiter.Server](https://img.shields.io/nuget/v/Arbiter.Server.svg)](https://www.nuget.org/packages/Arbiter.Server/)                                                                   | ASP.NET Core middleware, routing and diagnostics                  |
| [Arbiter.CommandQuery.Endpoints](#arbitercommandqueryendpoints)             | [![Arbiter.CommandQuery.Endpoints](https://img.shields.io/nuget/v/Arbiter.CommandQuery.Endpoints.svg)](https://www.nuget.org/packages/Arbiter.CommandQuery.Endpoints/)                   | Minimal API endpoints for base Commands and Queries               |
| [Arbiter.CommandQuery.Mvc](#arbitercommandquerymvc)                         | [![Arbiter.CommandQuery.Mvc](https://img.shields.io/nuget/v/Arbiter.CommandQuery.Mvc.svg)](https://www.nuget.org/packages/Arbiter.CommandQuery.Mvc/)                                     | MVC Controllers for base Commands and Queries                     |
| [Arbiter.Mapping](#arbitermapping)                                          | [![Arbiter.Mapping](https://img.shields.io/nuget/v/Arbiter.Mapping.svg)](https://www.nuget.org/packages/Arbiter.Mapping/)                                                                | Source-generated, compile-time object mapping                     |
| [Arbiter.Dispatcher.Server](#arbiterdispatcherserver)                       | [![Arbiter.Dispatcher.Server](https://img.shields.io/nuget/v/Arbiter.Dispatcher.Server.svg)](https://www.nuget.org/packages/Arbiter.Dispatcher.Server/)                                  | Server-side endpoint for Blazor WASM dispatcher requests          |
| [Arbiter.Dispatcher.Client](#arbiterdispatcherclient)                       | [![Arbiter.Dispatcher.Client](https://img.shields.io/nuget/v/Arbiter.Dispatcher.Client.svg)](https://www.nuget.org/packages/Arbiter.Dispatcher.Client/)                                  | Client dispatcher for WASM and Server Interactive modes           |
| [Arbiter.Components](https://www.nuget.org/packages/Arbiter.Components/)    | [![Arbiter.Components](https://img.shields.io/nuget/v/Arbiter.Components.svg)](https://www.nuget.org/packages/Arbiter.Components/)                                                       | Blazor building blocks for list, view, and edit pages             |

## Arbiter.Mediation

A lightweight and extensible implementation of the Mediator pattern for .NET applications, designed for clean, modular architectures like Vertical Slice Architecture and CQRS.

### Mediation Installation

The Arbiter Mediation library is available on nuget.org via package name `Arbiter.Mediation`.

To install Arbiter Mediation, run the following command in the Package Manager Console

```powershell
Install-Package Arbiter.Mediation
```

OR

```shell
dotnet add package Arbiter.Mediation
```

### Mediation Features

- Request with response handling using `IRequest<TResponse>` and `IRequestHandler<TRequest, TResponse>`
- Notifications (Events) using `INotification` and `INotificationHandler<TNotification>`
- Pipeline Behaviors, like middleware, using `IPipelineBehavior<TRequest, TResponse>`
- Dependence Injection based resolution of handlers and behaviors via scoped `IServiceProvider`

### Define Request

```csharp
public class Ping : IRequest<Pong>
{
    public string? Message { get; set; }
}
```

### Implement Handler

```csharp
public class PingHandler : IRequestHandler<Ping, Pong>
{
    public async ValueTask<Pong?> Handle(
        Ping request,
        CancellationToken cancellationToken = default)
    {
        // Simulate some work
        await Task.Delay(100, cancellationToken);

        return new Pong { Message = $"{request.Message} Pong" };
    }
}
```

### Define Pipeline Behavior

```csharp
public class PingBehavior : IPipelineBehavior<Ping, Pong>
{
    public async ValueTask<Pong?> Handle(
        Ping request,
        RequestHandlerDelegate<Pong> next,
        CancellationToken cancellationToken = default)
    {
        // Do something before the request is handled
        var response = await next(cancellationToken);
        // Do something after the request is handled

        return response;
    }
}
```

### Register Handlers

```csharp
// Register Mediator services
services.AddMediator();

// Register handlers
services.TryAddTransient<IRequestHandler<Ping, Pong>, PingHandler>();

// Optionally register pipeline behaviors, supports multiple behaviors
services.AddTransient<IPipelineBehavior<Ping, Pong>, PingBehavior>();
```

### Send Request

```csharp
public class PingController : ControllerBase
{
    private readonly IMediator _mediator;

    public PingController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        string? message = null,
        CancellationToken? cancellationToken = default)
    {
        var request = new Ping { Message = message };
        var response = await _mediator.Send<Ping, Pong>(request, cancellationToken);

        return Ok(response);
    }
}
```

### OpenTelemetry Integration

The mediator provides built-in support for OpenTelemetry tracing and metrics without requiring additional packages:

```csharp
using Arbiter.Mediation;

services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource(MediatorTelemetry.SourceName)
        .AddAspNetCoreInstrumentation()
        .AddConsoleExporter()
    )
    .WithMetrics(metrics => metrics
        .AddMeter(MediatorTelemetry.MeterName)
        .AddAspNetCoreInstrumentation()
        .AddConsoleExporter()
    );
```

## Arbiter.CommandQuery

Command Query Responsibility Segregation (CQRS) framework based on mediator pattern

### CommandQuery Installation

The Arbiter Command Query library is available on nuget.org via package name `Arbiter.CommandQuery`.

To install Arbiter Command Query, run the following command in the Package Manager Console

```powershell
Install-Package Arbiter.CommandQuery
```

OR

```shell
dotnet add package Arbiter.CommandQuery
```

### CommandQuery Features

- Base commands and queries for common CRUD operations
- Generics base handlers for implementing common CRUD operations
- Common behaviors for audit, caching, soft delete, multi-tenant
- Source-generated view model to data model mapping via `Arbiter.Mapping`
- Entity Framework Core handlers for common CRUD operations
- MongoDB handlers for common CRUD operations

### CommandQuery Usage

Register Command Query services via dependency injection

```csharp
services.AddCommandQuery();
```

### Query By ID

```csharp
// sample user claims
var principal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, "JohnDoe") }));

var query = new EntityIdentifierQuery<int, ProductReadModel>(principal, 123);

// Send the query to the mediator for execution
var result = await mediator.Send(query);
```

### Query By Filter

```csharp
var entityQuery = new EntityQuery
{
    Filter = new EntityFilter { Name = "Status", Operator = FilterOperators.Equal, Value = "Active" },
    Sort = new[] { new EntitySort { Name = "Name", Direction = SortDirections.Ascending } },
    Page = 1,
    PageSize = 20
};

var query = new EntityPagedQuery<ProductReadModel>(principal, entityQuery);

// Send the query to the mediator for execution
var pagedResult = await mediator.Send(query);
```

### Update Command

```csharp
var id = 123; // The ID of the entity to update
var updateModel = new ProductUpdateModel
{
    Name = "Updated Product",
    Description = "Updated description of the product",
    Price = 29.99m
};

var command = new EntityUpdateCommand<int, ProductUpdateModel, ProductReadModel>(principal, id, updateModel);

// Send the command to the mediator for execution
var result = await mediator.Send(command);
```

## Arbiter.Mapping

Source-generated, compile-time object mapping with support for custom property expressions and `IQueryable` projection.

### Mapping Installation

The Arbiter Mapping library is available on nuget.org via package name `Arbiter.Mapping`.

```powershell
Install-Package Arbiter.Mapping
```

OR

```shell
dotnet add package Arbiter.Mapping
```

### Mapping Features

- Source-generated mapping implementations via `[GenerateMapper]` attribute and `MapperProfile<TSource, TDestination>`
- Automatic property matching by name and type
- Custom property mapping with `ConfigureMapping` and `MappingBuilder` fluent API
- `IQueryable` projection support for Entity Framework and other query providers
- Zero runtime reflection — fully AOT compatible
- Support for records, `init` properties, and primary constructors

### Define a Mapper

Create a partial class that inherits from `MapperProfile<TSource, TDestination>` and apply the `[GenerateMapper]` attribute:

```csharp
[GenerateMapper]
public partial class ProductToReadModelMapper : MapperProfile<Product, ProductReadModel>
{
    protected override void ConfigureMapping(MappingBuilder<Product, ProductReadModel> mapping)
    {
        mapping.Property(d => d.CategoryName).From(s => s.Category!.Name);
        mapping.Property(d => d.OrderCount).From(s => s.Orders.Count());
    }
}
```

### Register Mappers

```csharp
services.AddSingleton<IMapper<Product, ProductReadModel>, ProductToReadModelMapper>();
services.AddSingleton<IMapper, ServiceProviderMapper>();
```

### Use the Mapper

```csharp
public class ProductService
{
    private readonly IMapper<Product, ProductReadModel> _mapper;

    public ProductService(IMapper<Product, ProductReadModel> mapper) => _mapper = mapper;

    public ProductReadModel GetProduct(Product product) => _mapper.Map(product);
}
```

## Arbiter.CommandQuery.EntityFramework

Entity Framework Core handlers for the base Commands and Queries

### EntityFramework Installation

```powershell
Install-Package Arbiter.CommandQuery.EntityFramework
```

OR

```shell
dotnet add package Arbiter.CommandQuery.EntityFramework
```

### EntityFramework Usage

Register via dependency injection

```csharp
// Add Entity Framework Core services
services.AddDbContext<TrackerContext>(options =>
    options.UseSqlServer(Configuration.GetConnectionString("TrackerConnection"))
);

// Register Command Query services
services.AddCommandQuery();

// Register source-generated mappers
services.AddSingleton<IMapper<Product, ProductReadModel>, ProductToReadModelMapper>();
services.AddSingleton<IMapper<ProductCreateModel, Product>, ProductCreateModelToProductMapper>();
services.AddSingleton<IMapper<ProductUpdateModel, Product>, ProductUpdateModelToProductMapper>();
services.AddSingleton<IMapper, ServiceProviderMapper>();

// Implement and register IValidator
services.AddSingleton<IValidator, MyValidator>();

// Register Entity Framework Core handlers for each Entity
services.AddEntityQueries<TrackerContext, Product, int, ProductReadModel>();
services.AddEntityCommands<TrackerContext, Product, int, ProductReadModel, ProductCreateModel, ProductUpdateModel>();
```

## Arbiter.CommandQuery.MongoDB

Mongo DB handlers for the base Commands and Queries

### MongoDB Installation

```powershell
Install-Package Arbiter.CommandQuery.MongoDB
```

OR

```shell
dotnet add package Arbiter.CommandQuery.MongoDB
```

### MongoDB Usage

Register via dependency injection

```csharp
// Add MongoDB Repository services
services.AddMongoRepository("Tracker");

// Register Command Query services
services.AddCommandQuery();

// Register source-generated mappers
services.AddSingleton<IMapper<Product, ProductReadModel>, ProductToReadModelMapper>();
services.AddSingleton<IMapper<ProductCreateModel, Product>, ProductCreateModelToProductMapper>();
services.AddSingleton<IMapper<ProductUpdateModel, Product>, ProductUpdateModelToProductMapper>();
services.AddSingleton<IMapper, ServiceProviderMapper>();

// Implement and register IValidator
services.AddSingleton<IValidator, MyValidator>();

// Register MongoDB handlers for each Entity
services.AddEntityQueries<IMongoEntityRepository<Product>, Product, string, ProductReadModel>();
services.AddEntityCommands<IMongoEntityRepository<Product>, Product, string, ProductReadModel, ProductCreateModel, ProductUpdateModel>();
```

## Arbiter.Server

ASP.NET Core middleware, endpoint routing and diagnostics with no dependency beyond the `Microsoft.AspNetCore.App` shared framework. Arbiter.CommandQuery.Endpoints and Arbiter.CommandQuery.Mvc build on it.

### Server Installation

```powershell
Install-Package Arbiter.Server
```

OR

```shell
dotnet add package Arbiter.Server
```

### Server Usage

```csharp
using Arbiter.Server;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// return exceptions as problem details; set an exception's status code and errors in its Exception.Data
// with the ProblemDetailsExtensions.StatusCodeDataKey and ErrorsDataKey keys
builder.Services.AddProblemDetails(ProblemDetailsExtensions.Configure);

// diagnostics routes, restricted to localhost by default; claims-check redacts credential headers and
// cookies, while the config-debugger, config-reload and cache-clear routes must be enabled; config-reload
// reloads every configuration provider, such as Azure Key Vault
builder.Services.AddDiagnosticRoutes(options =>
{
    options.ConfigurationEnabled = true;
    options.Redaction.RedactHeader("X-Api-Key");
});

// behind a proxy, configure the forwarded headers middleware from the ForwardedHeaders section, whose keys
// are the ForwardedHeadersOptions property names, such as ForwardedForHeaderName and KnownIPNetworks
builder.Services.ConfigureOptions<ForwardedHeadersOptionsSetup>();

var app = builder.Build();

// first, so logs and authorization see the client address the proxy forwards
app.UseForwardedHeaders();

// request logs carry the user name, id, login provider and authentication method; register before
// UseExceptionHandler so the logged status code is the response's, and add UseClaimLogging after
// UseAuthorization to carry them on every log written during the request
app.UseRequestLogging();

// write problem details for unhandled exceptions
app.UseExceptionHandler();

// map all registered IEndpointRoute services under /api
app.MapEndpointRoutes();
```

## Arbiter.CommandQuery.Endpoints

Minimal API endpoints for base Commands and Queries

### Endpoints Installation

```powershell
Install-Package Arbiter.CommandQuery.Endpoints
```

OR

```shell
dotnet add package Arbiter.CommandQuery.Endpoints
```

### Endpoints Usage

Register via dependency injection

```csharp
using Arbiter.CommandQuery.Endpoints;
using Arbiter.Server;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// add endpoints services
builder.Services.AddEndpointRoutes();

var app = builder.Build();

// map endpoint routes
app.MapEndpointRoutes();
```

### Example Endpoint

```csharp
public class ProductEndpoint : EntityCommandEndpointBase<int, ProductReadModel, ProductReadModel, ProductCreateModel, ProductUpdateModel>
{
    public ProductEndpoint(ILoggerFactory loggerFactory)
        : base(loggerFactory, "Product")
    {
    }
}

// Register endpoint, must support duplicate (IEnumerable) IEndpointRoute registrations
builder.Services.AddSingleton<IEndpointRoute, ProductEndpoint>();
```

## Arbiter.CommandQuery.Mvc

MVC Controllers for base Commands and Queries

### MVC Installation

```powershell
Install-Package Arbiter.CommandQuery.Mvc
```

OR

```shell
dotnet add package Arbiter.CommandQuery.Mvc
```

### MVC Usage

```csharp
using Arbiter.Server;

// return exceptions as problem details; DomainException status codes and errors are read from Exception.Data
builder.Services.AddProblemDetails(ProblemDetailsExtensions.Configure);

var app = builder.Build();

app.UseExceptionHandler();
```

## Arbiter.Dispatcher.Server

ASP.NET Core endpoint that receives dispatcher requests from Blazor WebAssembly clients and routes them through the mediator pipeline.

### Dispatcher Server Installation

```powershell
Install-Package Arbiter.Dispatcher.Server
```

OR

```shell
dotnet add package Arbiter.Dispatcher.Server
```

### Dispatcher Server Features

- Single `POST /api/dispatcher/send` endpoint accepting JSON and MessagePack payloads
- Resolves the request CLR type from the `X-Message-Request-Type` HTTP header
- Injects the current `ClaimsPrincipal` into any request that implements `IRequestPrincipal`
- Returns RFC 7807 Problem Details on error

### Dispatcher Server Usage

Register and map the dispatcher endpoint in the Blazor host project:

```csharp
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

// Register the server dispatcher for Interactive Server rendering
builder.Services.AddServerDispatcher();

// Register the DispatcherEndpoint and MessagePack serializer options
builder.Services.AddDispatcherService();

var app = builder.Build();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Client.Routes).Assembly);

// Map the POST /api/dispatcher/send route and require authorization
app.MapDispatcherService().RequireAuthorization();

app.Run();
```

## Arbiter.Dispatcher.Client

Client-side `IDispatcher` abstraction for Blazor components, with implementations for WebAssembly (JSON and MessagePack) and Server Interactive render modes.

### Dispatcher Client Installation

```powershell
Install-Package Arbiter.Dispatcher.Client
```

OR

```shell
dotnet add package Arbiter.Dispatcher.Client
```

### Dispatcher Client Features

- `IDispatcher` abstraction used by Blazor components — transport is resolved by the DI container
- `MessagePackDispatcher` and `JsonDispatcher` for WebAssembly: serialize requests and POST to `/api/dispatcher/send`
- `ServerDispatcher` for Interactive Server: delegates directly to `IMediator` with no HTTP hop
- `DispatcherDataService` with high-level `Get`, `Page`, `Create`, `Update`, `Save`, `Delete` methods
- `ModelStateLoader` and `ModelStateEditor` for loading and editing entities in Blazor components

### Dispatcher Client Usage

#### WASM client project

```csharp
var builder = WebAssemblyHostBuilder.CreateDefault(args);

// Register the MessagePack dispatcher for WebAssembly rendering
builder.Services
    .AddMessagePackDispatcher((sp, client) =>
    {
        client.BaseAddress = new Uri(builder.HostEnvironment.BaseAddress);
    });

await builder.Build().RunAsync();
```

#### Send a query from a Blazor component

```csharp
public class UserDetailPage : ComponentBase
{
    [Inject] public required IDispatcher Dispatcher { get; set; }

    private UserReadModel? _user;

    protected override async Task OnInitializedAsync()
    {
        var principal = new ClaimsPrincipal(); // supply from AuthenticationStateProvider
        var query = new EntityIdentifierQuery<int, UserReadModel>(principal, userId);

        _user = await Dispatcher
            .Send<EntityIdentifierQuery<int, UserReadModel>, UserReadModel>(
                query,
                CancellationToken.None);
    }
}
```

#### Use DispatcherDataService for higher-level access

```csharp
// Subclass DispatcherDataService to supply the authenticated user
public class DataService : DispatcherDataService
{
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public DataService(IDispatcher dispatcher, AuthenticationStateProvider authProvider)
        : base(dispatcher)
    {
        _authenticationStateProvider = authProvider;
    }

    public override async ValueTask<ClaimsPrincipal?> GetUser(
        CancellationToken cancellationToken = default)
    {
        var state = await _authenticationStateProvider.GetAuthenticationStateAsync();
        return state?.User;
    }
}

// Register the subclass
builder.Services.AddTransient<IDispatcherDataService, DataService>();

// Use in a component
var user = await dataService.Get<int, UserReadModel>(userId);
var pagedResult = await dataService.Page<UserReadModel>(entityQuery);
var newUser = await dataService.Create<UserCreateModel, UserReadModel>(createModel);
```

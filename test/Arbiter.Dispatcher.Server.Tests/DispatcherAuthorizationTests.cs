using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;

using Arbiter.CommandQuery;
using Arbiter.Mediation;

using MessagePack;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using ProblemDetails = Arbiter.CommandQuery.Models.ProblemDetails;

namespace Arbiter.Dispatcher.Server.Tests;

public class DispatcherAuthorizationTests
{
    private const string UserHeader = "X-Test-User";
    private const string RolesHeader = "X-Test-Roles";
    private const string ApiScheme = "Api";
    private const string ApiUserHeader = "X-Api-User";

    // runs one request through routing, authentication, authorization and the dispatcher endpoint
    private static async Task<(int StatusCode, string? Result)> Send(
        Type requestType,
        string? userName = null,
        string? roles = null,
        Action<AuthorizationOptions>? configureAuthorization = null,
        Action<IEndpointConventionBuilder>? configureEndpoint = null,
        string? requestTypeName = null)
    {
        var (app, pipeline) = CreatePipeline(configureAuthorization, configureEndpoint);
        await using var _ = app;

        return await Send(app, pipeline, requestTypeName ?? requestType.AssemblyQualifiedName!, userName, roles);
    }

    private static (WebApplication App, RequestDelegate Pipeline) CreatePipeline(
        Action<AuthorizationOptions>? configureAuthorization = null,
        Action<IEndpointConventionBuilder>? configureEndpoint = null,
        Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddMediator();
        builder.Services.AddTransient<IRequestHandler<ProtectedRequest, string>, PingHandler<ProtectedRequest>>();
        builder.Services.AddTransient<IRequestHandler<AnonymousRequest, string>, PingHandler<AnonymousRequest>>();
        builder.Services.AddTransient<IRequestHandler<AdminRequest, string>, PingHandler<AdminRequest>>();
        builder.Services.AddTransient<IRequestHandler<AnonymousAdminRequest, string>, PingHandler<AnonymousAdminRequest>>();
        builder.Services.AddTransient<IRequestHandler<AnonymousGenericRequest<int>, string>, PingHandler<AnonymousGenericRequest<int>>>();
        builder.Services.AddTransient<IRequestHandler<AnonymousGenericRequest<string>, string>, PingHandler<AnonymousGenericRequest<string>>>();
        builder.Services.AddTransient<IRequestHandler<ApiRequest, string>, PingHandler<ApiRequest>>();

        builder.Services
            .AddAuthentication(TestAuthenticationHandler.SchemeName)
            .AddScheme<TestAuthenticationOptions, TestAuthenticationHandler>(TestAuthenticationHandler.SchemeName, _ => { })
            .AddScheme<TestAuthenticationOptions, TestAuthenticationHandler>(ApiScheme, options => options.UserHeader = ApiUserHeader);

        builder.Services.AddAuthorization(configureAuthorization ?? (_ => { }));
        builder.Services.AddDispatcherService();
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();

        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();

        var endpoint = app.MapDispatcherService();
        configureEndpoint?.Invoke(endpoint);

        app.UseEndpoints(_ => { });

        var pipeline = ((IApplicationBuilder)app).Build();

        return (app, pipeline);
    }

    private static async Task<(int StatusCode, string? Result)> Send(
        WebApplication app,
        RequestDelegate pipeline,
        string requestTypeName,
        string? userName = null,
        string? roles = null)
    {
        var (response, body) = await Invoke(app, pipeline, requestTypeName, userName, roles);

        var result = response.StatusCode == StatusCodes.Status200OK
            ? JsonSerializer.Deserialize<string>(body)
            : null;

        return (response.StatusCode, result);
    }

    // the body is JSON, a request that fails authorization is rejected before the body is read
    private static async Task<(HttpResponse Response, byte[] Body)> Invoke(
        WebApplication app,
        RequestDelegate pipeline,
        string requestTypeName,
        string? userName = null,
        string? roles = null,
        string contentType = "application/json",
        IReadOnlyDictionary<string, string>? headers = null)
    {
        await using var scope = app.Services.CreateAsyncScope();

        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = DispatcherConstants.DispatcherEndpoint;
        context.Request.ContentType = contentType;
        context.Request.Headers[DispatcherConstants.RequestTypeHeader] = requestTypeName;
        context.Request.Body = new MemoryStream("""{"Message":"hello"}"""u8.ToArray());

        if (userName is not null)
            context.Request.Headers[UserHeader] = userName;

        if (roles is not null)
            context.Request.Headers[RolesHeader] = roles;

        foreach (var (name, value) in headers ?? new Dictionary<string, string>())
            context.Request.Headers[name] = value;

        using var responseBody = new MemoryStream();
        context.Response.Body = responseBody;

        // the hosting layer sets the accessor for a server request
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = context;

        await pipeline(context);

        return (context.Response, responseBody.ToArray());
    }

    private static void RequireAuthorization(IEndpointConventionBuilder endpoint)
        => endpoint.RequireAuthorization();

    [Test]
    public async Task ProtectedRequestIsChallengedForAnonymousUser()
    {
        var (statusCode, _) = await Send(typeof(ProtectedRequest), configureEndpoint: RequireAuthorization);

        statusCode.Should().Be(StatusCodes.Status401Unauthorized);
    }

    [Test]
    public async Task ProtectedRequestIsDispatchedForAuthenticatedUser()
    {
        var (statusCode, result) = await Send(typeof(ProtectedRequest), userName: "alice", configureEndpoint: RequireAuthorization);

        statusCode.Should().Be(StatusCodes.Status200OK);
        result.Should().Be("pong hello alice");
    }

    [Test]
    public async Task AllowAnonymousRequestIsDispatchedForAnonymousUser()
    {
        var (statusCode, result) = await Send(typeof(AnonymousRequest), configureEndpoint: RequireAuthorization);

        statusCode.Should().Be(StatusCodes.Status200OK);
        result.Should().Be("pong hello ");
    }

    [Test]
    public async Task AllowAnonymousRequestKeepsAuthenticatedUser()
    {
        var (statusCode, result) = await Send(typeof(AnonymousRequest), userName: "alice", configureEndpoint: RequireAuthorization);

        statusCode.Should().Be(StatusCodes.Status200OK);
        result.Should().Be("pong hello alice");
    }

    [Test]
    public async Task CachedPolicyIsEvaluatedForEachRequest()
    {
        var (app, pipeline) = CreatePipeline(configureEndpoint: RequireAuthorization);
        await using var _ = app;

        var protectedType = typeof(ProtectedRequest).AssemblyQualifiedName!;
        var anonymousType = typeof(AnonymousRequest).AssemblyQualifiedName!;

        (await Send(app, pipeline, protectedType, userName: "alice")).StatusCode.Should().Be(StatusCodes.Status200OK);
        (await Send(app, pipeline, protectedType)).StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        (await Send(app, pipeline, protectedType, userName: "bob")).Result.Should().Be("pong hello bob");
        (await Send(app, pipeline, anonymousType)).StatusCode.Should().Be(StatusCodes.Status200OK);
        (await Send(app, pipeline, protectedType)).StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
    }

    [Test]
    public async Task AllowAnonymousGenericRequestIsDispatchedForEachTypeArgument()
    {
        var (app, pipeline) = CreatePipeline(configureEndpoint: RequireAuthorization);
        await using var _ = app;

        var intType = typeof(AnonymousGenericRequest<int>).AssemblyQualifiedName!;
        var stringType = typeof(AnonymousGenericRequest<string>).AssemblyQualifiedName!;

        (await Send(app, pipeline, intType)).StatusCode.Should().Be(StatusCodes.Status200OK);
        (await Send(app, pipeline, stringType)).StatusCode.Should().Be(StatusCodes.Status200OK);
    }

    [Test]
    public async Task RequestAuthorizeRolesIsForbiddenWithoutRole()
    {
        var (statusCode, _) = await Send(typeof(AdminRequest), userName: "alice", configureEndpoint: RequireAuthorization);

        statusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Test]
    public async Task RequestAuthorizeRolesIsDispatchedWithRole()
    {
        var (statusCode, result) = await Send(typeof(AdminRequest), userName: "alice", roles: "Admin", configureEndpoint: RequireAuthorization);

        statusCode.Should().Be(StatusCodes.Status200OK);
        result.Should().Be("pong hello alice");
    }

    [Test]
    public async Task RequestAuthorizeAppliesWithoutRouteAuthorization()
    {
        var (statusCode, _) = await Send(typeof(AdminRequest));

        statusCode.Should().Be(StatusCodes.Status401Unauthorized);
    }

    [Test]
    public async Task RouteAuthorizationPolicyAppliesToRequest()
    {
        var (statusCode, _) = await Send(
            typeof(ProtectedRequest),
            userName: "alice",
            configureAuthorization: options => options.AddPolicy("Admin", policy => policy.RequireRole("Admin")),
            configureEndpoint: endpoint => endpoint.RequireAuthorization("Admin"));

        statusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Test]
    public async Task AllowAnonymousOverridesRequestAuthorize()
    {
        var (statusCode, _) = await Send(typeof(AnonymousAdminRequest), configureEndpoint: RequireAuthorization);

        statusCode.Should().Be(StatusCodes.Status200OK);
    }

    [Test]
    public async Task FallbackPolicyAppliesToProtectedRequest()
    {
        var (statusCode, _) = await Send(
            typeof(ProtectedRequest),
            configureAuthorization: options => options.FallbackPolicy = options.DefaultPolicy);

        statusCode.Should().Be(StatusCodes.Status401Unauthorized);
    }

    [Test]
    public async Task FallbackPolicyAllowsAnonymousRequest()
    {
        var (statusCode, _) = await Send(
            typeof(AnonymousRequest),
            configureAuthorization: options => options.FallbackPolicy = options.DefaultPolicy);

        statusCode.Should().Be(StatusCodes.Status200OK);
    }

    [Test]
    public async Task RouteAllowAnonymousAllowsEveryRequest()
    {
        var (statusCode, _) = await Send(
            typeof(AdminRequest),
            configureAuthorization: options => options.FallbackPolicy = options.DefaultPolicy,
            configureEndpoint: endpoint => endpoint.AllowAnonymous());

        statusCode.Should().Be(StatusCodes.Status200OK);
    }

    [Test]
    public async Task UnresolvedRequestTypeIsChallengedForAnonymousUser()
    {
        var (statusCode, _) = await Send(
            typeof(ProtectedRequest),
            configureEndpoint: RequireAuthorization,
            requestTypeName: "Missing.Request, Missing");

        statusCode.Should().Be(StatusCodes.Status401Unauthorized);
    }

    [Test]
    public async Task UnresolvedRequestTypeIsBadRequestForAuthenticatedUser()
    {
        var (statusCode, _) = await Send(
            typeof(ProtectedRequest),
            userName: "alice",
            configureEndpoint: RequireAuthorization,
            requestTypeName: "Missing.Request, Missing");

        statusCode.Should().Be(StatusCodes.Status400BadRequest);
    }

    [Test]
    public async Task RequestTypeSchemeUserIsTraced()
    {
        var activities = CaptureActivities(out var listener);
        using var _listener = listener;

        var (app, pipeline) = CreatePipeline(configureEndpoint: RequireAuthorization);
        await using var _ = app;

        // the default scheme does not authenticate the user, the scheme of the request type does
        var userName = $"api-{Guid.NewGuid():N}";
        var headers = new Dictionary<string, string> { [ApiUserHeader] = userName };
        var requestType = typeof(ApiRequest).AssemblyQualifiedName!;

        var (response, body) = await Invoke(app, pipeline, requestType, headers: headers);

        response.StatusCode.Should().Be(StatusCodes.Status200OK);
        JsonSerializer.Deserialize<string>(body).Should().Be($"pong hello {userName}");

        activities.Should().Contain(activity => Equals(activity.GetTagItem(DispatcherTelemetry.UserNameTag), userName));
    }

    [Test]
    [Arguments(null, "401")]
    [Arguments("alice", "403")]
    public async Task NotAuthorizedRequestIsTracedAsError(string? userName, string expectedErrorType)
    {
        var activities = CaptureActivities(out var listener);
        using var _listener = listener;

        var (app, pipeline) = CreatePipeline(configureEndpoint: RequireAuthorization);
        await using var _ = app;

        // a unique type name, other tests trace the same request types in parallel
        var requestType = typeof(TracedAdminRequest);
        var (response, _) = await Invoke(app, pipeline, requestType.AssemblyQualifiedName!, userName);

        response.StatusCode.Should().Be(int.Parse(expectedErrorType, CultureInfo.InvariantCulture));

        activities.Should().Contain(activity =>
            Equals(activity.GetTagItem(DispatcherTelemetry.RequestTypeTag), requestType.FullName)
            && activity.Status == ActivityStatusCode.Error
            && Equals(activity.GetTagItem("error.type"), expectedErrorType));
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

    [Test]
    public async Task RequestIsDispatchedWithoutAuthorization()
    {
        var (statusCode, _) = await Send(typeof(ProtectedRequest));

        statusCode.Should().Be(StatusCodes.Status200OK);
    }

    [Test]
    [Arguments(null, StatusCodes.Status401Unauthorized, "Unauthorized")]
    [Arguments("alice", StatusCodes.Status403Forbidden, "Forbidden")]
    public async Task NotAuthorizedRequestReturnsJsonProblemDetails(string? userName, int expectedStatus, string expectedTitle)
    {
        var (app, pipeline) = CreatePipeline(configureEndpoint: RequireAuthorization);
        await using var _ = app;

        var requestType = typeof(AdminRequest).AssemblyQualifiedName!;
        var (response, body) = await Invoke(app, pipeline, requestType, userName);

        response.StatusCode.Should().Be(expectedStatus);
        response.ContentType.Should().StartWith("application/problem+json");

        var problem = JsonSerializer.Deserialize<ProblemDetails>(body, JsonSerializerOptions.Web);
        problem.Should().NotBeNull();
        problem!.Status.Should().Be(expectedStatus);
        problem.Title.Should().Be(expectedTitle);
        problem.Detail.Should().NotBeNullOrEmpty();
    }

    [Test]
    [Arguments(null, StatusCodes.Status401Unauthorized, "Unauthorized")]
    [Arguments("alice", StatusCodes.Status403Forbidden, "Forbidden")]
    public async Task NotAuthorizedRequestReturnsMessagePackProblemDetails(string? userName, int expectedStatus, string expectedTitle)
    {
        var (app, pipeline) = CreatePipeline(configureEndpoint: RequireAuthorization);
        await using var _ = app;

        var requestType = typeof(AdminRequest).AssemblyQualifiedName!;
        var contentType = MessagePackDefaults.MessagePackContentType;
        var (response, body) = await Invoke(app, pipeline, requestType, userName, contentType: contentType);

        response.StatusCode.Should().Be(expectedStatus);
        response.ContentType.Should().Be(contentType);
        response.Headers[DispatcherConstants.ResponseTypeHeader].ToString().Should().Contain(nameof(ProblemDetails));

        var problem = MessagePackSerializer.Deserialize<ProblemDetails>(body, MessagePackDefaults.DefaultSerializerOptions);
        problem.Status.Should().Be(expectedStatus);
        problem.Title.Should().Be(expectedTitle);
    }

    [Test]
    public async Task NotAuthorizedRedirectIsNotReplaced()
    {
        Action<IServiceCollection> configureServices = services
            => services.AddSingleton<IAuthorizationMiddlewareResultHandler, RedirectResultHandler>();

        var (app, pipeline) = CreatePipeline(configureEndpoint: RequireAuthorization, configureServices: configureServices);
        await using var _ = app;

        var requestType = typeof(ProtectedRequest).AssemblyQualifiedName!;
        var (response, body) = await Invoke(app, pipeline, requestType);

        response.StatusCode.Should().Be(StatusCodes.Status302Found);
        response.Headers.Location.ToString().Should().Be("/login");
        body.Should().BeEmpty();
    }

    [Test]
    [Arguments(null)]
    [Arguments("alice")]
    public async Task CookieAuthenticationRedirectsBrowserRequest(string? userName)
    {
        var (app, pipeline) = CreatePipeline(configureEndpoint: RequireAuthorization, configureServices: AddCookieChallenge);
        await using var _ = app;

        var requestType = typeof(AdminRequest).AssemblyQualifiedName!;
        var (response, body) = await Invoke(app, pipeline, requestType, userName);

        response.StatusCode.Should().Be(StatusCodes.Status302Found);
        response.Headers.Location.ToString().Should().NotBeNullOrEmpty();
        body.Should().BeEmpty();
    }

    [Test]
    [Arguments(null, StatusCodes.Status401Unauthorized, "Unauthorized")]
    [Arguments("alice", StatusCodes.Status403Forbidden, "Forbidden")]
    public async Task CookieAuthenticationReturnsProblemDetailsForScriptRequest(string? userName, int expectedStatus, string expectedTitle)
    {
        var (app, pipeline) = CreatePipeline(configureEndpoint: RequireAuthorization, configureServices: AddCookieChallenge);
        await using var _ = app;

        var requestType = typeof(AdminRequest).AssemblyQualifiedName!;
        var headers = new Dictionary<string, string>
        {
            [DispatcherConstants.RequestedWithHeader] = DispatcherConstants.RequestedWithValue,
        };
        var (response, body) = await Invoke(app, pipeline, requestType, userName, headers: headers);

        response.StatusCode.Should().Be(expectedStatus);
        response.ContentType.Should().StartWith("application/problem+json");

        var problem = JsonSerializer.Deserialize<ProblemDetails>(body, JsonSerializerOptions.Web);
        problem!.Title.Should().Be(expectedTitle);
    }

    // users authenticate with the test scheme, challenge and forbid use cookie authentication of a web application
    private static void AddCookieChallenge(IServiceCollection services)
    {
        services.AddAuthentication().AddCookie();
        services.Configure<AuthenticationOptions>(options =>
        {
            options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            options.DefaultForbidScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        });
    }

    // redirects a failed authorization to a login page, the same as cookie authentication
    public sealed class RedirectResultHandler : IAuthorizationMiddlewareResultHandler
    {
        private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

        public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
        {
            if (authorizeResult.Succeeded)
                return _defaultHandler.HandleAsync(next, context, policy, authorizeResult);

            context.Response.Redirect("/login");
            return Task.CompletedTask;
        }
    }

    public abstract class PingRequest : IRequest<string>
    {
        public string? Message { get; set; }
    }

    public sealed class ProtectedRequest : PingRequest;

    [AllowAnonymous]
    public sealed class AnonymousRequest : PingRequest;

    [Authorize(Roles = "Admin")]
    public sealed class AdminRequest : PingRequest;

    [AllowAnonymous]
    [Authorize(Roles = "Admin")]
    public sealed class AnonymousAdminRequest : PingRequest;

    [AllowAnonymous]
    public sealed class AnonymousGenericRequest<T> : PingRequest;

    [Authorize(AuthenticationSchemes = ApiScheme)]
    public sealed class ApiRequest : PingRequest;

    [Authorize(Roles = "Admin")]
    public sealed class TracedAdminRequest : PingRequest;

    public sealed class PingHandler<TRequest>(IHttpContextAccessor httpContextAccessor) : IRequestHandler<TRequest, string>
        where TRequest : PingRequest
    {
        public ValueTask<string?> Handle(TRequest request, CancellationToken cancellationToken = default)
        {
            var userName = httpContextAccessor.HttpContext?.User.Identity?.Name;
            return ValueTask.FromResult<string?>($"pong {request.Message} {userName}");
        }
    }

    public sealed class TestAuthenticationOptions : AuthenticationSchemeOptions
    {
        public string UserHeader { get; set; } = DispatcherAuthorizationTests.UserHeader;
    }

    // authenticates the user named in the user header of the scheme, with the roles in the roles header
    public sealed class TestAuthenticationHandler(
        IOptionsMonitor<TestAuthenticationOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<TestAuthenticationOptions>(options, logger, encoder)
    {
        public const string SchemeName = "Test";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(Options.UserHeader, out var userName))
                return Task.FromResult(AuthenticateResult.NoResult());

            var claims = new List<Claim> { new(ClaimTypes.Name, userName.ToString()) };

            if (Request.Headers.TryGetValue(RolesHeader, out var roles))
                claims.AddRange(roles.ToString().Split(',').Select(role => new Claim(ClaimTypes.Role, role)));

            var identity = new ClaimsIdentity(claims, Scheme.Name);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, Scheme.Name);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}

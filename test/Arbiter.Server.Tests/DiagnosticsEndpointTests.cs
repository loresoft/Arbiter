using System.Globalization;
using System.Security.Claims;
using System.Text.Json;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Arbiter.Server.Tests;

public class DiagnosticsEndpointTests
{
    [Test]
    public void AddRoutesWithDefaultOptionsMapsOnlySafeRoutes()
    {
        // Arrange
        var endpoint = CreateEndpoint(new DiagnosticsEndpointOptions());
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        RoutePatterns(app).Should().BeEquivalentTo("claims-check");
    }

    [Test]
    public void AddRoutesWithCacheClearEnabledMapsCacheClearRoute()
    {
        // Arrange
        var endpoint = CreateEndpoint(new DiagnosticsEndpointOptions { CacheClearEnabled = true });
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        RoutePatterns(app).Should().Contain("cache-clear");
    }

    [Test]
    public void AddRoutesWithConfigurationEnabledMapsConfigurationRoute()
    {
        // Arrange
        var endpoint = CreateEndpoint(new DiagnosticsEndpointOptions { ConfigurationEnabled = true });
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        RoutePatterns(app).Should().BeEquivalentTo("config-debugger", "claims-check");
    }

    [Test]
    public void AddRoutesWithConfigurationReloadEnabledMapsConfigurationReloadRoute()
    {
        // Arrange
        var endpoint = CreateEndpoint(new DiagnosticsEndpointOptions { ConfigurationReloadEnabled = true });
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        RoutePatterns(app).Should().BeEquivalentTo("config-reload", "claims-check");
    }

    [Test]
    public void AddRoutesWithConfigurationReloadPolicyAppliesPolicyToConfigurationReloadRoute()
    {
        // Arrange
        var options = new DiagnosticsEndpointOptions
        {
            ConfigurationReloadEnabled = true,
            ConfigurationReloadPolicy = "Administrator",
        };

        var invocations = 0;
        options.ConfigureConfigurationReloadEndpoint = _ => invocations++;

        var endpoint = CreateEndpoint(options);
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        AuthorizationPolicies(app, "config-reload").Should().ContainSingle("Administrator");
        AuthorizationPolicies(app, "claims-check").Should().ContainSingle(LocalhostAuthorizationDefaults.PolicyName);
        invocations.Should().Be(1);
    }

    [Test]
    public async Task ConfigurationReloadReloadsProvidersAndSignalsChange()
    {
        // Arrange
        var source = new CountingConfigurationSource();
        var app = CreateApplication(
            services => services.AddDiagnosticRoutes(options => options.ConfigurationReloadEnabled = true),
            configuration => configuration.Add(source));

        app.MapEndpointRoutes();

        var configuration = app.Services.GetRequiredService<IConfiguration>();
        var loadCount = source.LoadCount;

        var changed = false;
        using var registration = configuration.GetReloadToken().RegisterChangeCallback(_ => changed = true, null);

        // Act
        var message = await InvokeAsync<string>(app, "/api/config-reload");

        // Assert
        message.Should().NotBeNullOrEmpty();

        source.LoadCount.Should().Be(loadCount + 1);
        configuration["ArbiterTest:LoadCount"].Should().Be(source.LoadCount.ToString(CultureInfo.InvariantCulture));

        changed.Should().BeTrue();
    }

    [Test]
    public void AddRoutesWithConfigurationPolicyAppliesPolicyToConfigurationRoute()
    {
        // Arrange
        var options = new DiagnosticsEndpointOptions
        {
            ConfigurationEnabled = true,
            ConfigurationPolicy = "Administrator",
        };

        var endpoint = CreateEndpoint(options);
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        AuthorizationPolicies(app, "config-debugger").Should().ContainSingle("Administrator");
        AuthorizationPolicies(app, "claims-check").Should().ContainSingle(LocalhostAuthorizationDefaults.PolicyName);
    }

    [Test]
    public async Task ConfigurationDebuggerReturnsValueFromLastProviderOrderedByKey()
    {
        // Arrange
        var app = CreateApplication(
            services => services.AddDiagnosticRoutes(options => options.ConfigurationEnabled = true),
            configuration => configuration
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ArbiterTest:Name"] = "first",
                    ["ArbiterTest:Only"] = "one",
                })
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ArbiterTest:Name"] = "second",
                }));

        app.MapEndpointRoutes();

        // Act
        var entries = await InvokeAsync<List<ConfigurationEntry>>(app, "/api/config-debugger");

        // Assert
        entries.Should().ContainSingle(e => e.Key == "ArbiterTest:Name")
            .Which.Value.Should().Be("second");

        entries.Should().ContainSingle(e => e.Key == "ArbiterTest:Only")
            .Which.Provider.Should().NotBeNullOrEmpty();

        // a parent section has no value of its own
        entries.Should().NotContain(e => e.Key == "ArbiterTest");

        entries.Select(e => e.Key).Should().BeInAscendingOrder(StringComparer.Ordinal);
    }

    [Test]
    public async Task ClaimsCheckRedactsConfiguredValues()
    {
        // Arrange
        var app = CreateApplication(services => services
            .AddDiagnosticRoutes(options => options.Redaction.RedactClaim(ClaimTypes.Email)));

        app.MapEndpointRoutes();

        // Act
        var result = await InvokeAsync<ClaimResult>(app, "/api/claims-check", context =>
        {
            context.Request.Headers.Authorization = "Bearer secret-token";
            context.Request.Headers["X-Request-Id"] = "request-1";
            context.Request.Headers.Cookie = ".AspNetCore.Cookies=secret-cookie; theme=dark";

            var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, "alice"),
                new Claim(ClaimTypes.Email, "alice@example.com"),
            ],
            authenticationType: "Test");

            context.User = new ClaimsPrincipal(identity);
        });

        // Assert
        result.Headers.Should().ContainSingle(h => h.Key == "Authorization")
            .Which.Value.Should().Be(RedactionOptions.DefaultMask);
        result.Headers.Should().ContainSingle(h => h.Key == "Cookie")
            .Which.Value.Should().Be(RedactionOptions.DefaultMask);
        result.Headers.Should().ContainSingle(h => h.Key == "X-Request-Id")
            .Which.Value.Should().Be("request-1");

        result.Cookies.Should().ContainSingle(c => c.Key == ".AspNetCore.Cookies")
            .Which.Value.Should().Be(RedactionOptions.DefaultMask);
        result.Cookies.Should().ContainSingle(c => c.Key == "theme")
            .Which.Value.Should().Be("dark");

        result.Claims.Should().ContainSingle(c => c.Type == ClaimTypes.Email)
            .Which.Value.Should().Be(RedactionOptions.DefaultMask);
        result.Claims.Should().ContainSingle(c => c.Type == ClaimTypes.Name)
            .Which.Value.Should().Be("alice");
    }

    [Test]
    public void AddRoutesWithAllRoutesDisabledMapsNoRoutes()
    {
        // Arrange
        var options = new DiagnosticsEndpointOptions
        {
            ClaimsCheckEnabled = false,
            CacheClearEnabled = false,
        };

        var endpoint = CreateEndpoint(options);
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        RoutePatterns(app).Should().BeEmpty();
    }

    [Test]
    public void AddRoutesWithAuthorizationPolicyAppliesPolicyToRoute()
    {
        // Arrange
        var options = new DiagnosticsEndpointOptions { AuthorizationPolicy = "Diagnostics" };

        var endpoint = CreateEndpoint(options);
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        AuthorizationPolicies(app, "claims-check").Should().ContainSingle("Diagnostics");
    }

    [Test]
    public void AddRoutesWithEndpointPolicyOverridesAuthorizationPolicy()
    {
        // Arrange
        var options = new DiagnosticsEndpointOptions
        {
            AuthorizationPolicy = "Diagnostics",
            ClaimsCheckPolicy = "Administrator",
        };

        var endpoint = CreateEndpoint(options);
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        AuthorizationPolicies(app, "claims-check").Should().ContainSingle("Administrator");
    }

    [Test]
    public void AddRoutesWithDefaultOptionsAppliesLocalhostPolicy()
    {
        // Arrange
        var endpoint = CreateEndpoint(new DiagnosticsEndpointOptions());
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        AuthorizationPolicies(app, "claims-check").Should().ContainSingle(LocalhostAuthorizationDefaults.PolicyName);
    }

    [Test]
    public void AddRoutesWithNullAuthorizationPolicyStillRequiresAuthorization()
    {
        // Arrange
        var options = new DiagnosticsEndpointOptions { AuthorizationPolicy = null };

        var endpoint = CreateEndpoint(options);
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        FindEndpoint(app, "claims-check").Metadata
            .GetOrderedMetadata<IAuthorizeData>()
            .Should().NotBeEmpty();
    }

    [Test]
    public void AddRoutesInvokesConfigureEndpointForEachMappedRoute()
    {
        // Arrange
        var invocations = 0;
        var options = new DiagnosticsEndpointOptions
        {
            CacheClearEnabled = true,
            ConfigureEndpoint = _ => invocations++,
        };

        var endpoint = CreateEndpoint(options);
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        invocations.Should().Be(2);
    }

    [Test]
    public void AddRoutesInvokesEndpointSpecificConfigureAction()
    {
        // Arrange
        var invocations = 0;
        var options = new DiagnosticsEndpointOptions
        {
            ConfigureClaimsCheckEndpoint = _ => invocations++,
        };

        var endpoint = CreateEndpoint(options);
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        invocations.Should().Be(1);
    }

    [Test]
    public void AddRoutesDoesNotInvokeConfigureActionForDisabledRoute()
    {
        // Arrange
        var invocations = 0;
        var options = new DiagnosticsEndpointOptions
        {
            ConfigureCacheClearEndpoint = _ => invocations++,
        };

        var endpoint = CreateEndpoint(options);
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        invocations.Should().Be(0);
    }

    [Test]
    public void AddRoutesMapsKeyedDiagnosticsRoutes()
    {
        // Arrange
        var endpoint = CreateEndpoint(new DiagnosticsEndpointOptions());
        var app = CreateApplication(services =>
            services.AddKeyedSingleton<IEndpointRoute, CustomDiagnosticsRoute>(DiagnosticsEndpoint.ServiceKey));

        // Act
        endpoint.AddRoutes(app);

        // Assert
        RoutePatterns(app).Should().BeEquivalentTo("claims-check", "custom-check");
    }

    [Test]
    public void AddDiagnosticRoutesCalledTwiceRegistersEndpointOnce()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddDiagnosticRoutes();
        services.AddDiagnosticRoutes();

        // Assert
        services
            .Where(descriptor => descriptor.ServiceType == typeof(IEndpointRoute) && !descriptor.IsKeyedService)
            .Should().ContainSingle();
    }

    [Test]
    public void MapEndpointRoutesMapsDiagnosticsRoutesUnderPrefix()
    {
        // Arrange
        var app = CreateApplication(services => services.AddDiagnosticRoutes(options => options.CacheClearEnabled = true));

        // Act
        app.MapEndpointRoutes();

        // Assert
        RoutePatterns(app).Should().BeEquivalentTo("/api/claims-check", "/api/cache-clear");
    }

    private static DiagnosticsEndpoint CreateEndpoint(DiagnosticsEndpointOptions options)
    {
        var optionsWrapper = global::Microsoft.Extensions.Options.Options.Create(options);
        return new(NullLogger<DiagnosticsEndpoint>.Instance, optionsWrapper);
    }

    private static WebApplication CreateApplication(
        Action<IServiceCollection>? configureServices = null,
        Action<IConfigurationBuilder>? configureConfiguration = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        configureConfiguration?.Invoke(builder.Configuration);
        configureServices?.Invoke(builder.Services);
        return builder.Build();
    }

    private static async Task<T> InvokeAsync<T>(
        WebApplication app,
        string pattern,
        Action<HttpContext>? configureRequest = null)
    {
        var endpoint = (RouteEndpoint)FindEndpoint(app, pattern);

        await using var scope = app.Services.CreateAsyncScope();

        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Method = HttpMethods.Get;
        context.Response.Body = new MemoryStream();
        configureRequest?.Invoke(context);

        await endpoint.RequestDelegate!(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);

        context.Response.Body.Position = 0;
        var result = await JsonSerializer.DeserializeAsync<T>(context.Response.Body, JsonSerializerOptions.Web);

        return result!;
    }

    private static IEnumerable<Endpoint> Endpoints(IEndpointRouteBuilder builder)
        => builder.DataSources.SelectMany(dataSource => dataSource.Endpoints);

    private static IEnumerable<string> RoutePatterns(IEndpointRouteBuilder builder)
        => Endpoints(builder).OfType<RouteEndpoint>().Select(route => route.RoutePattern.RawText!);

    private static Endpoint FindEndpoint(IEndpointRouteBuilder builder, string pattern)
        => Endpoints(builder)
            .OfType<RouteEndpoint>()
            .Single(route => route.RoutePattern.RawText == pattern);

    private static IEnumerable<string?> AuthorizationPolicies(IEndpointRouteBuilder builder, string pattern)
        => FindEndpoint(builder, pattern).Metadata
            .GetOrderedMetadata<IAuthorizeData>()
            .Select(data => data.Policy);

    private sealed class CustomDiagnosticsRoute : IEndpointRoute
    {
        public void AddRoutes(IEndpointRouteBuilder endpoints)
            => endpoints.MapGet("custom-check", () => "ok");
    }

    // stands in for a remote source such as Azure Key Vault, which only re-reads its values when loaded
    private sealed class CountingConfigurationSource : IConfigurationSource
    {
        public int LoadCount { get; private set; }

        public IConfigurationProvider Build(IConfigurationBuilder builder)
            => new CountingConfigurationProvider(this);

        private sealed class CountingConfigurationProvider(CountingConfigurationSource source) : ConfigurationProvider
        {
            public override void Load()
            {
                source.LoadCount++;
                Data["ArbiterTest:LoadCount"] = source.LoadCount.ToString(CultureInfo.InvariantCulture);
            }
        }
    }
}

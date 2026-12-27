using Arbiter.Server;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Arbiter.CommandQuery.Endpoints.Tests;

public class HealthCheckEndpointTests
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
        RoutePatterns(app).Should().BeEquivalentTo("health-check");
    }

    [Test]
    public void AddRoutesWithConfigurationEnabledDoesNotMapConfigurationRoute()
    {
        // Arrange
        // the config-debugger route is mapped by DiagnosticsEndpoint in Arbiter.Server
        var endpoint = CreateEndpoint(new DiagnosticsEndpointOptions { ConfigurationEnabled = true });
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        RoutePatterns(app).Should().BeEquivalentTo("health-check");
    }

    [Test]
    public void AddRoutesWithServerRoutesDisabledStillMapsHealthCheckRoute()
    {
        // Arrange
        // the health-check route has no option of its own; the Arbiter.Server route options do not apply to it
        var endpoint = CreateEndpoint(new DiagnosticsEndpointOptions { ClaimsCheckEnabled = false });
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        RoutePatterns(app).Should().BeEquivalentTo("health-check");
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
        AuthorizationPolicies(app, "health-check").Should().ContainSingle("Diagnostics");
    }

    [Test]
    public void AddRoutesWithOtherRoutePolicyAppliesAuthorizationPolicy()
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
        AuthorizationPolicies(app, "health-check").Should().ContainSingle("Diagnostics");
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
        AuthorizationPolicies(app, "health-check").Should().ContainSingle(LocalhostAuthorizationDefaults.PolicyName);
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
        FindEndpoint(app, "health-check").Metadata
            .GetOrderedMetadata<IAuthorizeData>()
            .Should().NotBeEmpty();
    }

    [Test]
    public void AddRoutesInvokesConfigureEndpointAction()
    {
        // Arrange
        var invocations = 0;
        var options = new DiagnosticsEndpointOptions
        {
            ConfigureEndpoint = _ => invocations++,
        };

        var endpoint = CreateEndpoint(options);
        var app = CreateApplication();

        // Act
        endpoint.AddRoutes(app);

        // Assert
        invocations.Should().Be(1);
    }

    [Test]
    public void MapEndpointRoutesWithDiagnosticRoutesMapsAllDiagnosticsRoutes()
    {
        // Arrange
        var app = CreateApplication(services => services
            .AddEndpointRoutes()
            .AddDiagnosticRoutes(options =>
            {
                options.ConfigurationEnabled = true;
                options.CacheClearEnabled = true;
            }));

        // Act
        app.MapEndpointRoutes();

        // Assert
        RoutePatterns(app).Should().BeEquivalentTo(
            "/api/config-debugger",
            "/api/health-check",
            "/api/claims-check",
            "/api/cache-clear");
    }

    [Test]
    public void MapEndpointRoutesWithoutDiagnosticRoutesMapsNoDiagnosticsRoutes()
    {
        // Arrange
        var app = CreateApplication(services => services.AddEndpointRoutes());

        // Act
        app.MapEndpointRoutes();

        // Assert
        RoutePatterns(app).Should().BeEmpty();
    }

    private static HealthCheckEndpoint CreateEndpoint(DiagnosticsEndpointOptions options)
    {
        var optionsWrapper = global::Microsoft.Extensions.Options.Options.Create(options);
        return new(NullLogger<HealthCheckEndpoint>.Instance, optionsWrapper);
    }

    private static WebApplication CreateApplication(Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        configureServices?.Invoke(builder.Services);
        return builder.Build();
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
}

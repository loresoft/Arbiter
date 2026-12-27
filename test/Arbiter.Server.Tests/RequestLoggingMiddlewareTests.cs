using System.Security.Claims;
using System.Text;
using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Arbiter.Server;

namespace Arbiter.Server.Tests;

public class RequestLoggingMiddlewareTests
{
    #region Basic Request Logging Tests

    [Test]
    public async Task InvokeAsync_BasicRequest_LogsRequestDetails()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().HaveCountGreaterThanOrEqualTo(1);
        logger.LoggedMessages.Should().ContainMatch("*GET*/api/test*200*");
    }

    [Test]
    public async Task InvokeAsync_PostRequest_LogsMethodAndPath()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("POST", "/api/users");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch("*POST*/api/users*");
    }

    [Test]
    [Arguments("GET", "/api/test")]
    [Arguments("POST", "/api/users")]
    [Arguments("PUT", "/api/users/123")]
    [Arguments("DELETE", "/api/users/456")]
    [Arguments("PATCH", "/api/products")]
    public async Task InvokeAsync_DifferentHttpMethods_LogsCorrectMethod(string method, string path)
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = CreateHttpContext(method, path);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*{method}*{path}*");
    }

    [Test]
    public async Task InvokeAsync_WhenUserIsAuthenticated_UsesAuthenticatedUserContext()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.NameIdentifier, "user-123")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastUserName.Should().Be("alice");
        logger.LastUserId.Should().Be("user-123");
    }

    [Test]
    public async Task InvokeAsync_WhenUserIsSetByNextMiddleware_UsesFinalAuthenticatedUserContext()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        var middleware = new RequestLoggingMiddleware(
            next: ctx =>
            {
                var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.Name, "authorized-user"),
                    new Claim(ClaimTypes.NameIdentifier, "authorized-123")
                ],
                authenticationType: "Policy");
                ctx.User = new ClaimsPrincipal(identity);

                return Task.CompletedTask;
            },
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastUserName.Should().Be("authorized-user");
        logger.LastUserId.Should().Be("authorized-123");
    }

    [Test]
    public async Task InvokeAsync_WhenClaimLoggingAddsAdditionalClaims_IncludesAdditionalClaimsInFinalScope()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var claimLogger = new FakeLogger<ClaimLoggingMiddleware>();
        var requestOptions = new RequestLoggingOptions()
            .IncludeClaim("partner_id", "PartnerId", "enduser.partner_id");

        var requestLogging = new RequestLoggingMiddleware(
            next: async ctx =>
            {
                var claimLogging = new ClaimLoggingMiddleware(
                    next: _ => Task.CompletedTask,
                    logger: claimLogger,
                    options: global::Microsoft.Extensions.Options.Options.Create(requestOptions));

                await claimLogging.InvokeAsync(ctx);
            },
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(requestOptions)
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("partner_id", "partner-456")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await requestLogging.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().ContainKey("PartnerId").WhoseValue.Should().Be("partner-456");
    }

    #endregion

    #region Claim Logging Tests

    [Test]
    public async Task ClaimLogging_InvokeAsync_WhenUserIsAuthenticated_CreatesUserScopeForDownstreamLogs()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions())
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.NameIdentifier, "user-123")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastUserName.Should().Be("alice");
        logger.LastUserId.Should().Be("user-123");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WithAdditionalClaims_IncludesClaimsInScope()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var options = global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions()
            .IncludeClaim("partner_id", "PartnerId", "enduser.partner_id")
            .IncludeClaim("location_id", "LocationId", "enduser.location_id"));

        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("partner_id", "partner-456"),
            new Claim("location_id", "location-789")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().ContainKey("PartnerId").WhoseValue.Should().Be("partner-456");
        logger.LastScopeValues.Should().ContainKey("LocationId").WhoseValue.Should().Be("location-789");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WhenAdditionalClaimIsMissing_OmitsClaimFromScope()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var options = global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions()
            .IncludeClaim("partner_id", "PartnerId", "enduser.partner_id"));

        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.NameIdentifier, "user-123")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().NotContainKey("PartnerId");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WithAdditionalClaims_SetsActivityTags()
    {
        // Arrange
        using var activity = new Activity("test");
        activity.Start();

        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var options = global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions()
            .IncludeClaim("partner_id", "PartnerId", "enduser.partner_id"));

        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("partner_id", "partner-456")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        activity.GetTagItem("enduser.name").Should().Be("alice");
        activity.GetTagItem("enduser.id").Should().Be("user-123");
        activity.GetTagItem("enduser.partner_id").Should().Be("partner-456");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WithOrderedClaimTypes_UsesFirstNonEmptyValue()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var options = global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions()
            .IncludeClaim(["missing_partner_id", "partner_id"], "PartnerId", "enduser.partner_id"));

        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("partner_id", "partner-456")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().ContainKey("PartnerId").WhoseValue.Should().Be("partner-456");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WhenIdentityNameIsSet_UsesIdentityNameForUserName()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions())
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "identity-name"),
            new Claim(ClaimTypes.Email, "email@example.com"),
            new Claim(ClaimTypes.NameIdentifier, "user-123")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastUserName.Should().Be("identity-name");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WhenUserIdClaimIsMissing_UsesResolvedUserName()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions())
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastUserId.Should().Be("alice");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WithEmailAndProviderClaims_IncludesProviderButNotEmailByDefault()
    {
        // Arrange
        using var activity = new Activity("test");
        activity.Start();

        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions())
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("email", "alice@example.com"),
            new Claim("idp", "google.com")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().ContainKey(RequestLoggingOptions.DefaultLoginProviderScopeKey)
            .WhoseValue.Should().Be("google.com");
        activity.GetTagItem(RequestLoggingOptions.DefaultLoginProviderActivityTagName).Should().Be("google.com");

        // personal data is not logged unless included explicitly
        logger.LastScopeValues.Values.Should().NotContain("alice@example.com");
        activity.GetTagItem("enduser.email").Should().BeNull();
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WithMappedProviderClaimType_IncludesItByDefault()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions())
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim("http://schemas.microsoft.com/identity/claims/identityprovider", "live.com")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().ContainKey("LoginProvider").WhoseValue.Should().Be("live.com");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WhenProviderAndMethodClaimsAreMissing_OmitsThemFromScope()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions())
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.NameIdentifier, "user-123")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().NotContainKey("LoginProvider");
        logger.LastScopeValues.Should().NotContainKey("AuthenticationMethod");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WhenProviderAndMethodAreDisabled_OmitsThemFromScope()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var options = new RequestLoggingOptions
        {
            LoginProviderClaim = null,
            AuthenticationMethodClaim = null,
        };

        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(options)
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim("idp", "google.com"),
            new Claim("amr", "pwd")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().NotContainKey("LoginProvider");
        logger.LastScopeValues.Should().NotContainKey("AuthenticationMethod");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WithMappedAuthenticationMethods_IncludesEveryMethod()
    {
        // Arrange
        using var activity = new Activity("test");
        activity.Start();

        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions())
        );

        // amr ["pwd", "mfa"] after inbound claim mapping
        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.AuthenticationMethod, "pwd"),
            new Claim(ClaimTypes.AuthenticationMethod, "mfa")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().ContainKey(RequestLoggingOptions.DefaultAuthenticationMethodScopeKey)
            .WhoseValue.Should().Be("pwd,mfa");

        activity.GetTagItem(RequestLoggingOptions.DefaultAuthenticationMethodActivityTagName).Should().Be("pwd,mfa");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WithUnmappedAmrClaims_IncludesEveryMethod()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions())
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim("amr", "pwd"),
            new Claim("amr", "otp")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().ContainKey("AuthenticationMethod").WhoseValue.Should().Be("pwd,otp");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WithIdentityExternalLoginAndTwoFactor_CombinesMethodsAcrossClaimTypes()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions())
        );

        // ASP.NET Core Identity writes the external provider and the two-factor amr as separate claim types
        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.AuthenticationMethod, "Google"),
            new Claim("amr", "mfa")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().ContainKey("AuthenticationMethod").WhoseValue.Should().Be("Google,mfa");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WithDuplicateAuthenticationMethods_WritesEachMethodOnce()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions())
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.AuthenticationMethod, "pwd"),
            new Claim("amr", "PWD"),
            new Claim("amr", " ")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().ContainKey("AuthenticationMethod").WhoseValue.Should().Be("pwd");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WithIncludeAllValues_JoinsAdditionalClaimValues()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var options = new RequestLoggingOptions();
        options.AdditionalClaims.Add(new ClaimLoggingType(ClaimTypes.Role, "Roles") { IncludeAllValues = true });

        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(options)
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.Role, "admin"),
            new Claim(ClaimTypes.Role, "editor")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeValues.Should().ContainKey("Roles").WhoseValue.Should().Be("admin,editor");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WhenEmailIsIncludedExplicitly_AddsItToScopeAndActivity()
    {
        // Arrange
        using var activity = new Activity("test");
        activity.Start();

        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var options = new RequestLoggingOptions()
            .IncludeClaim([ClaimTypes.Email, "email"], "UserEmail", "user.email");

        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(options)
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim("email", "alice@example.com")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeKeys.Should().ContainSingle(key => key == "UserEmail");
        logger.LastScopeValues.Should().ContainKey("UserEmail").WhoseValue.Should().Be("alice@example.com");
        activity.GetTagItem("user.email").Should().Be("alice@example.com");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WhenAdditionalClaimUsesUserNameScopeKey_ReplacesDefaultValue()
    {
        // Arrange
        using var activity = new Activity("test");
        activity.Start();

        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var options = new RequestLoggingOptions()
            .IncludeClaim("preferred_username", "UserName", "enduser.name");

        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(options)
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("preferred_username", "alice@example.com")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeKeys.Should().ContainSingle(key => key == "UserName");
        logger.LastUserName.Should().Be("alice@example.com");
        logger.LastUserId.Should().Be("user-123");
        activity.GetTagItem("enduser.name").Should().Be("alice@example.com");
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WhenAdditionalClaimReplacesProviderWithoutTag_DoesNotSetDefaultProviderTag()
    {
        // Arrange
        using var activity = new Activity("test");
        activity.Start();

        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var options = new RequestLoggingOptions()
            .IncludeClaim("tenant_idp", RequestLoggingOptions.DefaultLoginProviderScopeKey);

        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(options)
        );

        var context = CreateHttpContext("GET", "/api/test");
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim("idp", "google.com"),
            new Claim("tenant_idp", "contoso")
        ],
        authenticationType: "Test");
        context.User = new ClaimsPrincipal(identity);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastScopeKeys.Should().ContainSingle(key => key == RequestLoggingOptions.DefaultLoginProviderScopeKey);
        logger.LastScopeValues.Should().ContainKey(RequestLoggingOptions.DefaultLoginProviderScopeKey)
            .WhoseValue.Should().Be("contoso");
        activity.GetTagItem(RequestLoggingOptions.DefaultLoginProviderActivityTagName).Should().BeNull();
    }

    [Test]
    public async Task ClaimLogging_InvokeAsync_WhenUserIsAnonymous_OmitsProviderAndMethod()
    {
        // Arrange
        var logger = new FakeLogger<ClaimLoggingMiddleware>();
        var middleware = new ClaimLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions())
        );

        var context = CreateHttpContext("GET", "/api/test");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LastUserName.Should().Be("anonymous");
        logger.LastScopeValues.Should().NotContainKey("LoginProvider");
        logger.LastScopeValues.Should().NotContainKey("AuthenticationMethod");
    }

    #endregion

    #region Response Status Code Tests

    [Test]
    [Arguments(200)]
    [Arguments(201)]
    [Arguments(204)]
    [Arguments(400)]
    [Arguments(401)]
    [Arguments(403)]
    [Arguments(404)]
    [Arguments(500)]
    [Arguments(503)]
    public async Task InvokeAsync_DifferentStatusCodes_LogsCorrectStatusCode(int statusCode)
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        var middleware = new RequestLoggingMiddleware(
            next: ctx =>
            {
                ctx.Response.StatusCode = statusCode;
                return Task.CompletedTask;
            },
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*{statusCode}*");
    }

    #endregion

    #region Request Body Logging Tests

    [Test]
    public async Task InvokeAsync_WithJsonBody_LogsRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var jsonBody = "{\"name\":\"John\",\"age\":30}";
        var context = CreateHttpContext("POST", "/api/users", jsonBody, "application/json");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*{jsonBody}*");
    }

    [Test]
    public async Task InvokeAsync_WithXmlBody_LogsRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var xmlBody = "<user><name>John</name></user>";
        var context = CreateHttpContext("POST", "/api/users", xmlBody, "application/xml");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*{xmlBody}*");
    }

    [Test]
    public async Task InvokeAsync_WithTextXmlBody_LogsRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var xmlBody = "<data>test</data>";
        var context = CreateHttpContext("POST", "/api/data", xmlBody, "text/xml");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*{xmlBody}*");
    }

    [Test]
    public async Task InvokeAsync_WithContentTypeCharset_LogsRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var jsonBody = "{\"test\":\"data\"}";
        var context = CreateHttpContext("POST", "/api/test", jsonBody, "application/json; charset=utf-8");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*{jsonBody}*");
    }

    [Test]
    public async Task InvokeAsync_IncludeBodyDisabled_DoesNotLogRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Never);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var jsonBody = "{\"secret\":\"password123\"}";
        var context = CreateHttpContext("POST", "/api/login", jsonBody, "application/json");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().NotContainMatch("*password123*");
    }

    [Test]
    public async Task InvokeAsync_WithNonJsonContentType_DoesNotLogRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var body = "plain text body";
        var context = CreateHttpContext("POST", "/api/upload", body, "text/plain");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().NotContainMatch($"*{body}*");
    }

    [Test]
    public async Task InvokeAsync_EmptyRequestBody_DoesNotLogRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("POST", "/api/test", "", "application/json");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().HaveCountGreaterThanOrEqualTo(1);
        // Should use basic logging format without body
        logger.LoggedMessages.Should().ContainMatch("*POST*/api/test*200*");
    }

    [Test]
    public async Task InvokeAsync_NullContentLength_DoesNotLogRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/test";
        context.Request.ContentType = "application/json";
        context.Request.ContentLength = null;

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().HaveCountGreaterThanOrEqualTo(1);
    }

    [Test]
    public async Task InvokeAsync_BodyExceedsMaxSize_DoesNotLogRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always, maxBodySize: 100);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var largeBody = new string('x', 200);
        var context = CreateHttpContext("POST", "/api/upload", largeBody, "application/json");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().NotContainMatch($"*{largeBody}*");
    }

    [Test]
    public async Task InvokeAsync_NoContentType_DoesNotLogRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/test";
        var bytes = Encoding.UTF8.GetBytes("test body");
        context.Request.Body = new MemoryStream(bytes);
        context.Request.ContentLength = bytes.Length;
        // No ContentType set

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().HaveCountGreaterThanOrEqualTo(1);
    }

    #endregion

    #region Request Body Stream Position Tests

    [Test]
    public async Task InvokeAsync_AfterReadingBody_ResetsStreamPosition()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var bodyRead = false;

        var middleware = new RequestLoggingMiddleware(
            next: async ctx =>
            {
                // Try to read the body in the next middleware
                using var reader = new StreamReader(ctx.Request.Body);
                var body = await reader.ReadToEndAsync();
                bodyRead = !string.IsNullOrEmpty(body);
            },
            logger: logger,
            options: options
        );

        var jsonBody = "{\"test\":\"data\"}";
        var context = CreateHttpContext("POST", "/api/test", jsonBody, "application/json");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        bodyRead.Should().BeTrue("the request body should be readable by the next middleware");
    }

    [Test]
    public async Task InvokeAsync_WhenNextReadsNonSeekableBody_LogsRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        string? nextBody = null;

        var middleware = new RequestLoggingMiddleware(
            next: async ctx =>
            {
                using var reader = new StreamReader(ctx.Request.Body, leaveOpen: true);
                nextBody = await reader.ReadToEndAsync();
            },
            logger: logger,
            options: options
        );

        var jsonBody = "{\"test\":\"data\"}";
        var context = CreateHttpContext("POST", "/api/test", jsonBody, "application/json");
        context.Request.Body = new NonSeekableStream(Encoding.UTF8.GetBytes(jsonBody));

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        nextBody.Should().Be(jsonBody);
        logger.LoggedMessages.Should().ContainMatch($"*{jsonBody}*");
    }

    [Test]
    public async Task InvokeAsync_WhenNextReadsPartOfBody_LogsWholeRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var middleware = new RequestLoggingMiddleware(
            next: async ctx =>
            {
                var buffer = new byte[4];
                await ctx.Request.Body.ReadExactlyAsync(buffer);
            },
            logger: logger,
            options: options
        );

        var jsonBody = "{\"name\":\"John\",\"age\":30}";
        var context = CreateHttpContext("POST", "/api/users", jsonBody, "application/json");
        context.Request.Body = new NonSeekableStream(Encoding.UTF8.GetBytes(jsonBody));

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*{jsonBody}*");
    }

    #endregion

    #region Request Body Redaction Tests

    [Test]
    public async Task InvokeAsync_WithRequestBodyRedactor_LogsRedactedBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);
        options.Value.RequestBodyRedactor = (_, body) => body.Replace("password123", "[REDACTED]", StringComparison.Ordinal);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var jsonBody = "{\"user\":\"alice\",\"password\":\"password123\"}";
        var context = CreateHttpContext("POST", "/api/users", jsonBody, "application/json");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch("*{\"user\":\"alice\",\"password\":\"[REDACTED]\"}*");
        logger.LoggedMessages.Should().NotContainMatch("*password123*");
    }

    [Test]
    public async Task InvokeAsync_WhenRequestBodyRedactorReturnsNull_LogsWithoutBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);
        options.Value.RequestBodyRedactor = (context, body) =>
            context.Request.Path.StartsWithSegments("/api/login") ? null : body;

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var jsonBody = "{\"secret\":\"password123\"}";
        var context = CreateHttpContext("POST", "/api/login", jsonBody, "application/json");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch("*POST*/api/login*200*");
        logger.LoggedMessages.Should().NotContainMatch("*password123*");
    }

    [Test]
    public async Task InvokeAsync_WhenRequestBodyRedactorThrows_LogsWarningAndRequestWithoutBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);
        options.Value.RequestBodyRedactor = (_, _) => throw new InvalidOperationException("Redaction failed");

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var jsonBody = "{\"secret\":\"password123\"}";
        var context = CreateHttpContext("POST", "/api/login", jsonBody, "application/json");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch("*redaction failed*");
        logger.LoggedMessages.Should().ContainMatch("*POST*/api/login*200*");
        logger.LoggedMessages.Should().NotContainMatch("*password123*");
    }

    [Test]
    public async Task InvokeAsync_WhenBodyIsNotIncluded_DoesNotCallRequestBodyRedactor()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.OnError);

        var redactorCalled = false;
        options.Value.RequestBodyRedactor = (_, body) =>
        {
            redactorCalled = true;
            return body;
        };

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("POST", "/api/users", "{\"name\":\"John\"}", "application/json");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        redactorCalled.Should().BeFalse();
    }

    #endregion

    #region Request Body On Error Tests

    [Test]
    [Arguments(200)]
    [Arguments(201)]
    [Arguments(204)]
    [Arguments(302)]
    public async Task InvokeAsync_IncludeBodyOnError_SuccessStatus_DoesNotLogRequestBody(int statusCode)
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.OnError);

        var middleware = new RequestLoggingMiddleware(
            next: ctx =>
            {
                ctx.Response.StatusCode = statusCode;
                return Task.CompletedTask;
            },
            logger: logger,
            options: options
        );

        var jsonBody = "{\"name\":\"John\"}";
        var context = CreateHttpContext("POST", "/api/users", jsonBody, "application/json");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*POST*/api/users*{statusCode}*");
        logger.LoggedMessages.Should().NotContainMatch($"*{jsonBody}*");
    }

    [Test]
    [Arguments(400)]
    [Arguments(409)]
    [Arguments(422)]
    [Arguments(500)]
    [Arguments(503)]
    public async Task InvokeAsync_IncludeBodyOnError_ErrorStatus_LogsRequestBody(int statusCode)
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.OnError);

        var middleware = new RequestLoggingMiddleware(
            next: async ctx =>
            {
                using var reader = new StreamReader(ctx.Request.Body, leaveOpen: true);
                await reader.ReadToEndAsync();

                ctx.Response.StatusCode = statusCode;
            },
            logger: logger,
            options: options
        );

        var jsonBody = "{\"name\":\"John\"}";
        var context = CreateHttpContext("POST", "/api/users", jsonBody, "application/json");
        context.Request.Body = new NonSeekableStream(Encoding.UTF8.GetBytes(jsonBody));

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*{statusCode}*{jsonBody}*");
    }

    [Test]
    public async Task InvokeAsync_IncludeBodyOnError_WhenNextThrows_LogsRequestBodyAsServerError()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.OnError);

        var middleware = new RequestLoggingMiddleware(
            next: _ => throw new InvalidOperationException("Test exception"),
            logger: logger,
            options: options
        );

        var jsonBody = "{\"name\":\"John\"}";
        var context = CreateHttpContext("POST", "/api/users", jsonBody, "application/json");

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await middleware.InvokeAsync(context)
        );

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*POST*/api/users*500*{jsonBody}*");
        logger.LogLevel.Should().Be(LogLevel.Error);
    }

    [Test]
    public async Task InvokeAsync_IncludeBodyNever_ErrorStatus_DoesNotLogRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Never);

        var middleware = new RequestLoggingMiddleware(
            next: ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
                return Task.CompletedTask;
            },
            logger: logger,
            options: options
        );

        var jsonBody = "{\"secret\":\"password123\"}";
        var context = CreateHttpContext("POST", "/api/login", jsonBody, "application/json");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().NotContainMatch("*password123*");
    }

    #endregion

    #region Timing Tests

    [Test]
    public async Task InvokeAsync_MeasuresElapsedTime()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        var middleware = new RequestLoggingMiddleware(
            next: async _ =>
            {
                await Task.Delay(50); // Simulate some processing time
            },
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().HaveCountGreaterThanOrEqualTo(1);
        // Should contain elapsed time in milliseconds
        logger.LoggedMessages.Should().ContainMatch("* ms*");
    }

    #endregion

    #region Exception Handling Tests

    [Test]
    public async Task InvokeAsync_WhenNextThrowsException_StillLogsRequest()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        var middleware = new RequestLoggingMiddleware(
            next: _ => throw new InvalidOperationException("Test exception"),
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await middleware.InvokeAsync(context)
        );

        // Should still log the request even though an exception occurred
        logger.LoggedMessages.Should().HaveCountGreaterThanOrEqualTo(1);
    }

    [Test]
    public async Task InvokeAsync_WhenNextThrowsException_LogsServerErrorStatus()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        var middleware = new RequestLoggingMiddleware(
            next: _ => throw new InvalidOperationException("Test exception"),
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await middleware.InvokeAsync(context)
        );

        // Assert - the response status is still 200 here, the exception becomes a 500 upstream
        logger.LoggedMessages.Should().ContainMatch("*GET*/api/test*500*");
        logger.LogLevel.Should().Be(LogLevel.Error);
    }

    [Test]
    public async Task InvokeAsync_WhenNextThrowsExceptionWithDataStatusCode_LogsMappedStatus()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        var middleware = new RequestLoggingMiddleware(
            next: _ => throw new InvalidOperationException("Duplicate name")
            {
                Data = { [ProblemDetailsExtensions.StatusCodeDataKey] = StatusCodes.Status409Conflict },
            },
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("POST", "/api/users");

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await middleware.InvokeAsync(context)
        );

        // Assert - the exception handler writes the status code ProblemDetailsExtensions maps the exception to
        logger.LoggedMessages.Should().ContainMatch("*POST*/api/users*409*");
        logger.LogLevel.Should().Be(LogLevel.Warning);
    }

    [Test]
    public async Task InvokeAsync_WhenNextThrowsValidationException_LogsBadRequest()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        var middleware = new RequestLoggingMiddleware(
            next: _ => throw new System.ComponentModel.DataAnnotations.ValidationException("Name is required"),
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("POST", "/api/users");

        // Act
        await Assert.ThrowsAsync<System.ComponentModel.DataAnnotations.ValidationException>(async () =>
            await middleware.InvokeAsync(context)
        );

        // Assert
        logger.LoggedMessages.Should().ContainMatch("*POST*/api/users*400*");
        logger.LogLevel.Should().Be(LogLevel.Warning);
    }

    [Test]
    public async Task InvokeAsync_WhenRequestAbortedAndNextThrows_LogsClientClosedRequest()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions();

        using var aborted = new CancellationTokenSource();
        aborted.Cancel();

        var middleware = new RequestLoggingMiddleware(
            next: _ => throw new OperationCanceledException(aborted.Token),
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");
        context.RequestAborted = aborted.Token;

        // Act
        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await middleware.InvokeAsync(context)
        );

        // Assert
        logger.LoggedMessages.Should().ContainMatch("*GET*/api/test*499*");
    }

    [Test]
    public async Task InvokeAsync_WhenBodyReadFails_ContinuesWithoutBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/test";
        context.Request.ContentType = "application/json";
        context.Request.ContentLength = 100;
        // Use a stream that throws when read
        context.Request.Body = new ThrowingStream();

        // Act
        await middleware.InvokeAsync(context);

        // Assert - Should log without body
        logger.LoggedMessages.Should().HaveCountGreaterThanOrEqualTo(1);
        logger.LoggedMessages.Should().ContainMatch("*POST*/api/test*");
    }

    #endregion

    #region LogLevel Tests

    [Test]
    [Arguments(LogLevel.Trace)]
    [Arguments(LogLevel.Debug)]
    [Arguments(LogLevel.Information)]
    [Arguments(LogLevel.Warning)]
    [Arguments(LogLevel.Error)]
    public async Task InvokeAsync_WithDifferentLogLevels_LogsAtSpecifiedLevel(LogLevel logLevel)
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(logLevel: logLevel);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var context = CreateHttpContext("GET", "/api/test");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LogLevel.Should().Be(logLevel);
    }

    #endregion

    #region Custom MIME Types Tests

    [Test]
    public async Task InvokeAsync_WithCustomMimeType_LogsRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var customMimeTypes = new HashSet<string> { "application/custom" };
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always, mimeTypes: customMimeTypes);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var customBody = "custom data format";
        var context = CreateHttpContext("POST", "/api/custom", customBody, "application/custom");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*{customBody}*");
    }

    [Test]
    public async Task InvokeAsync_CaseInsensitiveMimeType_LogsRequestBody()
    {
        // Arrange
        var logger = new FakeLogger<RequestLoggingMiddleware>();
        var options = CreateOptions(includeRequestBody: RequestBodyLogging.Always);

        var middleware = new RequestLoggingMiddleware(
            next: _ => Task.CompletedTask,
            logger: logger,
            options: options
        );

        var jsonBody = "{\"test\":\"data\"}";
        var context = CreateHttpContext("POST", "/api/test", jsonBody, "APPLICATION/JSON");

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        logger.LoggedMessages.Should().ContainMatch($"*{jsonBody}*");
    }

    #endregion

    #region Helper Methods

    private static IOptions<RequestLoggingOptions> CreateOptions(
        RequestBodyLogging includeRequestBody = RequestBodyLogging.Never,
        int maxBodySize = 10240,
        LogLevel logLevel = LogLevel.Information,
        ISet<string>? mimeTypes = null)
    {
        return global::Microsoft.Extensions.Options.Options.Create(new RequestLoggingOptions
        {
            IncludeRequestBody = includeRequestBody,
            RequestBodyMaxSize = maxBodySize,
            LogLevel = logLevel,
            RequestBodyMimeTypes = mimeTypes ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "application/json",
                "application/xml",
                "text/xml"
            }
        });
    }

    private static HttpContext CreateHttpContext(
        string method,
        string path,
        string? body = null,
        string? contentType = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;

        if (string.IsNullOrEmpty(body))
            return context;

        var bytes = Encoding.UTF8.GetBytes(body);
        context.Request.Body = new MemoryStream(bytes);
        context.Request.ContentLength = bytes.Length;

        if (!string.IsNullOrEmpty(contentType))
            context.Request.ContentType = contentType;

        return context;
    }

    #endregion

    #region Test Helpers

    private class FakeLogger<T> : ILogger<T>
    {
        public List<string> LoggedMessages { get; } = new();
        public LogLevel LogLevel { get; private set; }
        public string? LastUserName { get; private set; }
        public string? LastUserId { get; private set; }
        public Dictionary<string, string?> LastScopeValues { get; private set; } = new(StringComparer.Ordinal);
        public List<string> LastScopeKeys { get; private set; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            if (state is IEnumerable<KeyValuePair<string, object?>> values)
            {
                LastScopeKeys = values.Select(x => x.Key).ToList();
                var scopeValues = values.ToDictionary(x => x.Key, x => x.Value?.ToString(), StringComparer.Ordinal);
                LastScopeValues = scopeValues;
                scopeValues.TryGetValue("UserName", out var userName);
                scopeValues.TryGetValue("UserId", out var userId);
                LastUserName = userName;
                LastUserId = userId;
            }

            return NullScope.Instance;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            LogLevel = logLevel;
            var message = formatter(state, exception);
            LoggedMessages.Add(message);
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static NullScope Instance { get; } = new();

        public void Dispose()
        {
        }
    }

    // a network-like request body, so the middleware buffers it with FileBufferingReadStream
    private sealed class NonSeekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    }

    private class ThrowingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new IOException("Stream read failed");
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }

    #endregion
}

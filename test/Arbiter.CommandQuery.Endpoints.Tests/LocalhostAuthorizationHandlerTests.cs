using System.Net;
using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Arbiter.CommandQuery.Endpoints.Tests;

public class LocalhostAuthorizationHandlerTests
{
    [Test]
    public async Task HandleAsyncWithRemoteAddressLogsWarning()
    {
        // Arrange
        var logger = new FakeLogger<LocalhostAuthorizationHandler>();
        var handler = new LocalhostAuthorizationHandler(logger);
        var requirement = new LocalhostAuthorizationRequirement();
        var requirements = new[] { requirement };
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.1");

        var user = new ClaimsPrincipal();
        var authorizationContext = new AuthorizationHandlerContext(requirements, user, httpContext);

        // Act
        await handler.HandleAsync(authorizationContext);

        // Assert
        authorizationContext.HasSucceeded.Should().BeFalse();
        logger.LogLevel.Should().Be(LogLevel.Warning);
        logger.Messages.Should().ContainSingle().Which.Should().Contain("192.0.2.1");
    }

    [Test]
    public async Task HandleAsyncWithLoopbackAddressDoesNotLogWarning()
    {
        // Arrange
        var logger = new FakeLogger<LocalhostAuthorizationHandler>();
        var handler = new LocalhostAuthorizationHandler(logger);
        var requirement = new LocalhostAuthorizationRequirement();
        var requirements = new[] { requirement };
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.RemoteIpAddress = IPAddress.Loopback;

        var user = new ClaimsPrincipal();
        var authorizationContext = new AuthorizationHandlerContext(requirements, user, httpContext);

        // Act
        await handler.HandleAsync(authorizationContext);

        // Assert
        authorizationContext.HasSucceeded.Should().BeTrue();
        logger.Messages.Should().BeEmpty();
    }

    private sealed class FakeLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = new();

        public LogLevel LogLevel { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            LogLevel = logLevel;
            Messages.Add(formatter(state, exception));
        }
    }
}

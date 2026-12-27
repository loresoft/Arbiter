using System.Security.Claims;

namespace Arbiter.Server.Tests;

public class RedactionOptionsTests
{
    [Test]
    [Arguments("Authorization")]
    [Arguments("authorization")]
    [Arguments("Proxy-Authorization")]
    [Arguments("Cookie")]
    public void RedactWithDefaultHeaderReturnsMask(string name)
    {
        // Arrange
        var options = new RedactionOptions();

        // Act
        var result = options.Redact(RedactionTarget.Header, name, "secret");

        // Assert
        result.Should().Be(RedactionOptions.DefaultMask);
    }

    [Test]
    public void RedactWithUnlistedHeaderReturnsValue()
    {
        // Arrange
        var options = new RedactionOptions();

        // Act
        var result = options.Redact(RedactionTarget.Header, "Accept", "application/json");

        // Assert
        result.Should().Be("application/json");
    }

    [Test]
    [Arguments(".AspNetCore.Cookies")]
    [Arguments(".AspNetCore.CookiesC1")]
    [Arguments(".aspnetcore.antiforgery.abc123")]
    public void RedactWithAspNetCoreCookieReturnsMask(string name)
    {
        // Arrange
        var options = new RedactionOptions();

        // Act
        var result = options.Redact(RedactionTarget.Cookie, name, "secret");

        // Assert
        result.Should().Be(RedactionOptions.DefaultMask);
    }

    [Test]
    public void RedactWithUnlistedCookieReturnsValue()
    {
        // Arrange
        var options = new RedactionOptions();

        // Act
        var result = options.Redact(RedactionTarget.Cookie, "theme", "dark");

        // Assert
        result.Should().Be("dark");
    }

    [Test]
    public void RedactWithClaimReturnsValueByDefault()
    {
        // Arrange
        var options = new RedactionOptions();

        // Act
        var result = options.Redact(RedactionTarget.Claim, ClaimTypes.Email, "alice@example.com");

        // Assert
        result.Should().Be("alice@example.com");
    }

    [Test]
    public void RedactClaimRedactsClaimType()
    {
        // Arrange
        var options = new RedactionOptions().RedactClaim(ClaimTypes.Email);

        // Act
        var result = options.Redact(RedactionTarget.Claim, ClaimTypes.Email, "alice@example.com");

        // Assert
        result.Should().Be(RedactionOptions.DefaultMask);
    }

    [Test]
    public void RedactClaimWithWildcardRedactsEveryClaim()
    {
        // Arrange
        var options = new RedactionOptions().RedactClaim("*");

        // Act
        var email = options.Redact(RedactionTarget.Claim, ClaimTypes.Email, "alice@example.com");
        var name = options.Redact(RedactionTarget.Claim, "name", "alice");

        // Assert
        email.Should().Be(RedactionOptions.DefaultMask);
        name.Should().Be(RedactionOptions.DefaultMask);
    }

    [Test]
    public void RedactNameRedactsAcrossAllTargets()
    {
        // Arrange
        var options = new RedactionOptions().Redact("sensitive");

        // Act
        var header = options.Redact(RedactionTarget.Header, "sensitive", "header-value");
        var cookie = options.Redact(RedactionTarget.Cookie, "sensitive", "cookie-value");
        var claim = options.Redact(RedactionTarget.Claim, "sensitive", "claim-value");

        // Assert
        header.Should().Be(RedactionOptions.DefaultMask);
        cookie.Should().Be(RedactionOptions.DefaultMask);
        claim.Should().Be(RedactionOptions.DefaultMask);
    }

    [Test]
    public void RedactHeaderWithPrefixRedactsMatchingHeadersOnly()
    {
        // Arrange
        var options = new RedactionOptions().RedactHeader("X-Api-*");

        // Act
        var key = options.Redact(RedactionTarget.Header, "X-Api-Key", "secret");
        var other = options.Redact(RedactionTarget.Header, "X-Request-Id", "request-1");

        // Assert
        key.Should().Be(RedactionOptions.DefaultMask);
        other.Should().Be("request-1");
    }

    [Test]
    public void RedactDoesNotApplyNameToOtherTargets()
    {
        // Arrange
        var options = new RedactionOptions().RedactClaim("session");

        // Act
        var result = options.Redact(RedactionTarget.Cookie, "session", "value");

        // Assert
        result.Should().Be("value");
    }

    [Test]
    public void RedactWithNullValueReturnsNull()
    {
        // Arrange
        var options = new RedactionOptions();

        // Act
        var result = options.Redact(RedactionTarget.Header, "Authorization", null);

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public void RedactWithCustomMaskReturnsCustomMask()
    {
        // Arrange
        var options = new RedactionOptions { Mask = "***" };

        // Act
        var result = options.Redact(RedactionTarget.Header, "Authorization", "Bearer token");

        // Assert
        result.Should().Be("***");
    }

    [Test]
    public void RedactAfterRemovingDefaultHeaderReturnsValue()
    {
        // Arrange
        var options = new RedactionOptions();
        options.Headers.Remove("authorization");

        // Act
        var result = options.Redact(RedactionTarget.Header, "Authorization", "Bearer token");

        // Assert
        result.Should().Be("Bearer token");
    }

    [Test]
    [Arguments("")]
    [Arguments(" ")]
    public void RedactHeaderWithBlankNameThrows(string name)
    {
        // Arrange
        var options = new RedactionOptions();

        // Act
        var act = () => options.RedactHeader(name);

        // Assert
        act.Should().Throw<ArgumentException>();
    }
}

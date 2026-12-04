using System.Net;
using System.Text;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;

namespace Arbiter.Server.Tests;

public class ForwardedHeadersOptionsSetupTests
{
    [Test]
    public void ConfigureSetsEveryPropertyFromMatchingKey()
    {
        // Act
        var options = Configure("""
            {
              "ForwardedHeaders": {
                "ForwardedHeaders": "XForwardedFor, XForwardedProto",
                "ForwardLimit": 2,
                "RequireHeaderSymmetry": true,
                "ForwardedForHeaderName": "CF-Connecting-IP",
                "ForwardedHostHeaderName": "X-Host",
                "ForwardedProtoHeaderName": "X-Proto",
                "ForwardedPrefixHeaderName": "X-Prefix",
                "OriginalForHeaderName": "X-Original-Client",
                "OriginalHostHeaderName": "X-Original-Server",
                "OriginalProtoHeaderName": "X-Original-Scheme",
                "OriginalPrefixHeaderName": "X-Original-Path",
                "KnownProxies": [ "203.0.113.10", "2001:db8::10" ],
                "KnownIPNetworks": [ "10.0.0.0/8", "2001:db8::/32" ],
                "AllowedHosts": [ "example.com", "*.example.com" ]
              }
            }
            """);

        // Assert
        options.ForwardedHeaders.Should().Be(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
        options.ForwardLimit.Should().Be(2);
        options.RequireHeaderSymmetry.Should().BeTrue();
        options.ForwardedForHeaderName.Should().Be("CF-Connecting-IP");
        options.ForwardedHostHeaderName.Should().Be("X-Host");
        options.ForwardedProtoHeaderName.Should().Be("X-Proto");
        options.ForwardedPrefixHeaderName.Should().Be("X-Prefix");
        options.OriginalForHeaderName.Should().Be("X-Original-Client");
        options.OriginalHostHeaderName.Should().Be("X-Original-Server");
        options.OriginalProtoHeaderName.Should().Be("X-Original-Scheme");
        options.OriginalPrefixHeaderName.Should().Be("X-Original-Path");
        options.KnownProxies.Should().Equal(IPAddress.Parse("203.0.113.10"), IPAddress.Parse("2001:db8::10"));
        options.KnownIPNetworks.Should().Equal(System.Net.IPNetwork.Parse("10.0.0.0/8"), System.Net.IPNetwork.Parse("2001:db8::/32"));
        options.AllowedHosts.Should().Equal("example.com", "*.example.com");
    }

    [Test]
    public void ConfigureWithMissingSectionKeepsDefaults()
    {
        // Arrange
        var defaults = new ForwardedHeadersOptions();

        // Act
        var options = Configure("{}");

        // Assert
        options.ForwardedHeaders.Should().Be(defaults.ForwardedHeaders);
        options.ForwardLimit.Should().Be(defaults.ForwardLimit);
        options.ForwardedForHeaderName.Should().Be(defaults.ForwardedForHeaderName);
        options.KnownProxies.Should().Equal(defaults.KnownProxies);
        options.KnownIPNetworks.Should().Equal(defaults.KnownIPNetworks);
        options.AllowedHosts.Should().BeEmpty();
    }

    [Test]
    public void ConfigureKeepsValuesNotConfigured()
    {
        // Arrange: the hosting platform's setup runs first when ASPNETCORE_FORWARDEDHEADERS_ENABLED is set
        var options = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedProto };

        // Act
        Configure(options, """{ "ForwardedHeaders": { "ForwardedForHeaderName": "CF-Connecting-IP" } }""");

        // Assert
        options.ForwardedHeaders.Should().Be(ForwardedHeaders.XForwardedProto);
        options.ForwardedForHeaderName.Should().Be("CF-Connecting-IP");
    }

    [Test]
    public void ConfigureWithListsReplacesDefaults()
    {
        // Act
        var options = Configure("""{ "ForwardedHeaders": { "KnownProxies": [ "203.0.113.10" ], "KnownIPNetworks": [] } }""");

        // Assert
        options.KnownProxies.Should().Equal(IPAddress.Parse("203.0.113.10"));
        options.KnownIPNetworks.Should().BeEmpty();
    }

    [Test]
    public void ConfigureWithSingleValueAddsOneListEntry()
    {
        // Act: an environment variable such as ForwardedHeaders__KnownProxies=203.0.113.10
        var options = Configure(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ForwardedHeaders:KnownProxies"] = "203.0.113.10" });

        // Assert
        options.KnownProxies.Should().Equal(IPAddress.Parse("203.0.113.10"));
    }

    [Test]
    public void ConfigureWithNullForwardLimitRemovesLimit()
    {
        // Act
        var options = Configure("""{ "ForwardedHeaders": { "ForwardLimit": null } }""");

        // Assert
        options.ForwardLimit.Should().BeNull();
    }

    [Test]
    [Arguments("ForwardedHeaders:ClientAddressHeader", "CF-Connecting-IP")]
    [Arguments("ForwardedHeaders:KnownNetworks:0", "10.0.0.0/8")]
    [Arguments("ForwardedHeaders:ForwardedHeaders", "XForwardedEverything")]
    [Arguments("ForwardedHeaders:ForwardLimit", "many")]
    [Arguments("ForwardedHeaders:RequireHeaderSymmetry", "sometimes")]
    [Arguments("ForwardedHeaders:ForwardedForHeaderName", "")]
    [Arguments("ForwardedHeaders:KnownProxies:0", "not-an-address")]
    [Arguments("ForwardedHeaders:KnownIPNetworks:0", "10.0.0.0/33")]
    [Arguments("ForwardedHeaders:KnownIPNetworks:0", "10.0.0.0")]
    [Arguments("ForwardedHeaders:AllowedHosts:0", " ")]
    public void ConfigureWithInvalidSettingThrows(string key, string value)
    {
        // Arrange
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal) { [key] = value };

        // Act
        var act = () => Configure(settings);

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{key.Split(':')[1]}*");
    }

    [Test]
    public void ConfigureWithNullOptionsThrows()
    {
        // Arrange
        var setup = new ForwardedHeadersOptionsSetup(new ConfigurationBuilder().Build());

        // Act
        var act = () => setup.Configure(null!);

        // Assert
        act.Should().Throw<ArgumentNullException>();
    }

    private static ForwardedHeadersOptions Configure(string json)
    {
        var options = new ForwardedHeadersOptions();
        Configure(options, json);
        return options;
    }

    private static void Configure(ForwardedHeadersOptions options, string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var configuration = new ConfigurationBuilder().AddJsonStream(stream).Build();

        new ForwardedHeadersOptionsSetup(configuration).Configure(options);
    }

    private static ForwardedHeadersOptions Configure(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var options = new ForwardedHeadersOptions();
        new ForwardedHeadersOptionsSetup(configuration).Configure(options);
        return options;
    }
}

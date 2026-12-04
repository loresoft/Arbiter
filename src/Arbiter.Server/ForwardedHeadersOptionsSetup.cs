using System.Net;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

// importing Microsoft.AspNetCore.HttpOverrides would make IPNetwork ambiguous with System.Net.IPNetwork
using ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders;

namespace Arbiter.Server;

/// <summary>
/// Configures <see cref="ForwardedHeadersOptions"/> from the <c>ForwardedHeaders</c> configuration section, whose keys
/// are the option property names, for example <c>ForwardedHeaders:ForwardedForHeaderName</c>.
/// </summary>
/// <remarks>
/// <para>
/// Only configured keys are applied; other properties keep their defaults, or the values the hosting platform applies
/// when it sets <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c>. A configured list (<c>KnownProxies</c>,
/// <c>KnownIPNetworks</c>, <c>AllowedHosts</c>) replaces the default list rather than adding to it, and an empty JSON
/// array clears it. A list can also be a single value, such as an environment variable, which is one entry. Unknown
/// keys, including the obsolete <c>KnownNetworks</c>, and values that can't be parsed throw an
/// <see cref="InvalidOperationException"/> when the options are first resolved, which stops the app from starting.
/// </para>
/// <para>
/// When <c>KnownProxies</c> and <c>KnownIPNetworks</c> are both empty, or <c>KnownIPNetworks</c> lists <c>0.0.0.0/0</c>
/// and <c>::/0</c>, forwarded headers are trusted from any peer. Only do that when the origin accepts traffic from the
/// proxy alone; otherwise any caller can send the header and claim any client address.
/// </para>
/// <example>
/// The following example reads the client address from the <c>CF-Connecting-IP</c> header that a Cloudflare proxy
/// sets, trusting it only from Cloudflare's networks:
/// <code>
/// builder.Services.ConfigureOptions&lt;ForwardedHeadersOptionsSetup&gt;();
///
/// var app = builder.Build();
///
/// // first, so logs, telemetry and authorization see the real client address
/// app.UseForwardedHeaders();
/// </code>
/// With the configuration in <c>appsettings.json</c>:
/// <code>
/// {
///   "ForwardedHeaders": {
///     "ForwardedHeaders": "XForwardedFor, XForwardedProto",
///     "ForwardedForHeaderName": "CF-Connecting-IP",
///     "KnownIPNetworks": [ "173.245.48.0/20", "2400:cb00::/32" ]
///   }
/// }
/// </code>
/// </example>
/// </remarks>
/// <param name="configuration">The application configuration that holds the <see cref="SectionName"/> section.</param>
public class ForwardedHeadersOptionsSetup(IConfiguration configuration) : IConfigureOptions<ForwardedHeadersOptions>
{
    /// <summary>
    /// The name of the configuration section the options are read from.
    /// </summary>
    public const string SectionName = "ForwardedHeaders";

    // keyed by property name so each configuration key matches the property it sets, KnownNetworks is obsolete in favor of KnownIPNetworks
    private static readonly Dictionary<string, Action<ForwardedHeadersOptions, IConfigurationSection>> Setters = new(StringComparer.OrdinalIgnoreCase)
    {
        [nameof(ForwardedHeadersOptions.ForwardedHeaders)] = (options, setting) => options.ForwardedHeaders = setting.Get<ForwardedHeaders>(),
        [nameof(ForwardedHeadersOptions.ForwardLimit)] = (options, setting) => options.ForwardLimit = setting.Get<int?>(),
        [nameof(ForwardedHeadersOptions.RequireHeaderSymmetry)] = (options, setting) => options.RequireHeaderSymmetry = setting.Get<bool>(),
        [nameof(ForwardedHeadersOptions.ForwardedForHeaderName)] = (options, setting) => options.ForwardedForHeaderName = ParseHeaderName(setting),
        [nameof(ForwardedHeadersOptions.ForwardedHostHeaderName)] = (options, setting) => options.ForwardedHostHeaderName = ParseHeaderName(setting),
        [nameof(ForwardedHeadersOptions.ForwardedProtoHeaderName)] = (options, setting) => options.ForwardedProtoHeaderName = ParseHeaderName(setting),
        [nameof(ForwardedHeadersOptions.ForwardedPrefixHeaderName)] = (options, setting) => options.ForwardedPrefixHeaderName = ParseHeaderName(setting),
        [nameof(ForwardedHeadersOptions.OriginalForHeaderName)] = (options, setting) => options.OriginalForHeaderName = ParseHeaderName(setting),
        [nameof(ForwardedHeadersOptions.OriginalHostHeaderName)] = (options, setting) => options.OriginalHostHeaderName = ParseHeaderName(setting),
        [nameof(ForwardedHeadersOptions.OriginalProtoHeaderName)] = (options, setting) => options.OriginalProtoHeaderName = ParseHeaderName(setting),
        [nameof(ForwardedHeadersOptions.OriginalPrefixHeaderName)] = (options, setting) => options.OriginalPrefixHeaderName = ParseHeaderName(setting),
        [nameof(ForwardedHeadersOptions.KnownProxies)] = (options, setting) => ReplaceList(options.KnownProxies, setting, ParseAddress),
        [nameof(ForwardedHeadersOptions.KnownIPNetworks)] = (options, setting) => ReplaceList(options.KnownIPNetworks, setting, ParseNetwork),
        [nameof(ForwardedHeadersOptions.AllowedHosts)] = (options, setting) => ReplaceList(options.AllowedHosts, setting, ParseHost),
    };

    private readonly IConfiguration _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

    /// <summary>
    /// Applies the keys of the <see cref="SectionName"/> configuration section to <paramref name="options"/>.
    /// </summary>
    /// <param name="options">The options to configure.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// A key isn't a supported <see cref="ForwardedHeadersOptions"/> property, or its value can't be parsed.
    /// </exception>
    public void Configure(ForwardedHeadersOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        foreach (var setting in _configuration.GetSection(SectionName).GetChildren())
        {
            if (!Setters.TryGetValue(setting.Key, out var set))
                throw new InvalidOperationException($"{setting.Path} isn't a supported {nameof(ForwardedHeadersOptions)} property. Supported keys are {string.Join(", ", Setters.Keys)}.");

            set(options, setting);
        }
    }

    private static void ReplaceList<T>(IList<T> list, IConfigurationSection setting, Func<IConfigurationSection, T> parse)
    {
        // a json array has an entry per element; a single value, for example from an environment variable, is one entry
        var entries = setting.GetChildren().ToList();
        if (entries.Count == 0 && !string.IsNullOrEmpty(setting.Value))
            entries.Add(setting);

        list.Clear();

        foreach (var entry in entries)
            list.Add(parse(entry));
    }

    private static string ParseHeaderName(IConfigurationSection setting)
        => string.IsNullOrWhiteSpace(setting.Value)
            ? throw new InvalidOperationException($"{setting.Path} must name a header, for example CF-Connecting-IP.")
            : setting.Value;

    private static IPAddress ParseAddress(IConfigurationSection entry)
        => IPAddress.TryParse(entry.Value, out var address)
            ? address
            : throw new InvalidOperationException($"{entry.Path} must be an IP address, for example 203.0.113.10.");

    private static IPNetwork ParseNetwork(IConfigurationSection entry)
        => IPNetwork.TryParse(entry.Value, out var network)
            ? network
            : throw new InvalidOperationException($"{entry.Path} must be a CIDR network, for example 10.0.0.0/8.");

    private static string ParseHost(IConfigurationSection entry)
        => string.IsNullOrWhiteSpace(entry.Value)
            ? throw new InvalidOperationException($"{entry.Path} must be a host, for example example.com or *.example.com.")
            : entry.Value;
}

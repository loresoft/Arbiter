using System.Diagnostics.CodeAnalysis;

using Microsoft.Net.Http.Headers;

namespace Arbiter.Server;

/// <summary>
/// Options used to redact the values of named headers, cookies and claims before they are returned or written.
/// </summary>
/// <remarks>
/// <para>
/// Names are compared case-insensitively. A name ending in <c>*</c> matches every name that starts with the text
/// before it, so <c>.AspNetCore.*</c> matches every ASP.NET Core cookie and <c>*</c> matches every name.
/// </para>
/// <para>
/// A redacted value is replaced by <see cref="Mask"/>; its name is kept, so it is still visible that the value was sent.
/// By default the <c>Authorization</c>, <c>Proxy-Authorization</c> and <c>Cookie</c> headers and the
/// <c>.AspNetCore.*</c> cookies (authentication, session and antiforgery) are redacted. Use <see cref="Redact(string)"/>
/// to redact a name across headers, cookies and claims.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// services.AddDiagnosticRoutes(options => options.Redaction
///     .RedactHeader("X-Api-Key")
///     .RedactCookie("session-*")
///     .RedactClaim(ClaimTypes.Email));
/// </code>
/// </example>
public class RedactionOptions
{
    /// <summary>
    /// The default text that replaces a redacted value.
    /// </summary>
    public const string DefaultMask = "[REDACTED]";

    /// <summary>
    /// Gets or sets the text that replaces a redacted value.
    /// </summary>
    /// <value>The replacement text. The default is <see cref="DefaultMask"/>.</value>
    public string Mask { get; set; } = DefaultMask;

    /// <summary>
    /// Gets the names of the headers whose values are redacted.
    /// </summary>
    public ISet<string> Headers { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        HeaderNames.Authorization,
        HeaderNames.ProxyAuthorization,
        HeaderNames.Cookie,
    };

    /// <summary>
    /// Gets the names of the cookies whose values are redacted.
    /// </summary>
    public ISet<string> Cookies { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".AspNetCore.*",
    };

    /// <summary>
    /// Gets the types of the claims whose values are redacted.
    /// </summary>
    public ISet<string> Claims { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);


    /// <summary>
    /// Redacts the value of the header with the specified <paramref name="name"/>.
    /// </summary>
    /// <param name="name">The header name, or a name prefix ending in <c>*</c>.</param>
    /// <returns>The current <see cref="RedactionOptions"/> instance for method chaining.</returns>
    public RedactionOptions RedactHeader(string name)
        => Add(Headers, name);

    /// <summary>
    /// Redacts the value of the cookie with the specified <paramref name="name"/>.
    /// </summary>
    /// <param name="name">The cookie name, or a name prefix ending in <c>*</c>.</param>
    /// <returns>The current <see cref="RedactionOptions"/> instance for method chaining.</returns>
    public RedactionOptions RedactCookie(string name)
        => Add(Cookies, name);

    /// <summary>
    /// Redacts the value of the claims with the specified <paramref name="claimType"/>.
    /// </summary>
    /// <param name="claimType">The claim type, or a claim type prefix ending in <c>*</c>.</param>
    /// <returns>The current <see cref="RedactionOptions"/> instance for method chaining.</returns>
    public RedactionOptions RedactClaim(string claimType)
        => Add(Claims, claimType);

    /// <summary>
    /// Redacts values with the specified name from headers, cookies and claims.
    /// </summary>
    /// <param name="name">The name, or a name prefix ending in <c>*</c>.</param>
    /// <returns>The current <see cref="RedactionOptions"/> instance for method chaining.</returns>
    public RedactionOptions Redact(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Headers.Add(name);
        Cookies.Add(name);
        Claims.Add(name);

        return this;
    }


    /// <summary>
    /// Determines whether the value of the named <paramref name="target"/> is redacted.
    /// </summary>
    /// <param name="target">The kind of value.</param>
    /// <param name="name">The header name, cookie name or claim type.</param>
    /// <returns><see langword="true"/> when the value is redacted; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="target"/> is not a defined <see cref="RedactionTarget"/>.</exception>
    public bool IsRedacted(RedactionTarget target, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var names = target switch
        {
            RedactionTarget.Header => Headers,
            RedactionTarget.Cookie => Cookies,
            RedactionTarget.Claim => Claims,
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown redaction target."),
        };

        return IsMatch(names, name);
    }

    /// <summary>
    /// Returns <see cref="Mask"/> when the value of the named <paramref name="target"/> is redacted; otherwise <paramref name="value"/>.
    /// </summary>
    /// <param name="target">The kind of value.</param>
    /// <param name="name">The header name, cookie name or claim type.</param>
    /// <param name="value">The value to redact.</param>
    /// <returns><see cref="Mask"/> when the value is redacted; otherwise <paramref name="value"/>. A <see langword="null"/> value is returned as is.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="target"/> is not a defined <see cref="RedactionTarget"/>.</exception>
    [return: NotNullIfNotNull(nameof(value))]
    public string? Redact(RedactionTarget target, string name, string? value)
        => value is not null && IsRedacted(target, name) ? Mask : value;


    private RedactionOptions Add(ISet<string> names, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        names.Add(name);

        return this;
    }

    private static bool IsMatch(ISet<string> names, string name)
    {
        if (names.Count == 0)
            return false;

        if (names.Contains(name))
            return true;

        // a trailing wildcard matches by prefix, a lone '*' matches every name
        foreach (var pattern in names)
        {
            if (pattern.Length == 0 || pattern[^1] != '*')
                continue;

            if (name.AsSpan().StartsWith(pattern.AsSpan(0, pattern.Length - 1), StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}

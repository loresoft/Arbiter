namespace Arbiter.Server;

/// <summary>
/// Identifies the kind of named value that <see cref="RedactionOptions"/> can redact.
/// </summary>
public enum RedactionTarget
{
    /// <summary>
    /// A request header, matched by header name.
    /// </summary>
    Header,

    /// <summary>
    /// A request cookie, matched by cookie name.
    /// </summary>
    Cookie,

    /// <summary>
    /// A user claim, matched by claim type.
    /// </summary>
    Claim,
}

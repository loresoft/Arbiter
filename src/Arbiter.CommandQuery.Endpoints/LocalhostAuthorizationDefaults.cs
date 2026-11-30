namespace Arbiter.CommandQuery.Endpoints;

/// <summary>
/// Defaults for the prebuilt localhost-only authorization policy used by <see cref="DiagnosticsEndpoint"/>.
/// </summary>
public static class LocalhostAuthorizationDefaults
{
    /// <summary>
    /// The name of the authorization policy that restricts access to requests originating from a loopback
    /// address (127.0.0.1, ::1).
    /// </summary>
    public const string PolicyName = "Arbiter.LocalhostOnly";
}

namespace Arbiter.Components;

/// <summary>
/// The context passed to the <see cref="ApplicationUpdateAlert.ChildContent"/> template of <see cref="ApplicationUpdateAlert"/>.
/// </summary>
public sealed class ApplicationUpdateContext
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicationUpdateContext"/> class.
    /// </summary>
    /// <param name="clientVersion">The version of the application the browser is running.</param>
    /// <param name="serverVersion">The version of the application the server is running.</param>
    /// <param name="refresh">The action that reloads the browser to load the new version.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="refresh"/> is <see langword="null"/>.</exception>
    public ApplicationUpdateContext(string? clientVersion, string? serverVersion, Action refresh)
    {
        ArgumentNullException.ThrowIfNull(refresh);

        ClientVersion = clientVersion;
        ServerVersion = serverVersion;
        Refresh = refresh;
    }

    /// <summary>
    /// Gets the version of the application the browser is running.
    /// </summary>
    public string? ClientVersion { get; }

    /// <summary>
    /// Gets the version of the application the server is running.
    /// </summary>
    public string? ServerVersion { get; }

    /// <summary>
    /// Gets the action that reloads the browser to load the new version, for use as a button click handler.
    /// </summary>
    public Action Refresh { get; }
}

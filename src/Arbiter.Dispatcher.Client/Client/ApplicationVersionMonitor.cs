using Arbiter.CommandQuery.Options;

using Microsoft.Extensions.Options;

namespace Arbiter.Dispatcher.Client;

/// <summary>
/// Detects when the server runs a different version of the application than the client.
/// </summary>
/// <remarks>
/// <para>
/// A Blazor WebAssembly client keeps running the version it was loaded with until the browser is refreshed. When a new
/// version of the application is deployed, a browser that stays open sends requests from the previous client to the new
/// server, which can fail when the requests or models changed between the versions.
/// </para>
/// <para>
/// <see cref="ApplicationVersionHandler"/> reports the version the server returns in the
/// <see cref="DispatcherConstants.ServerVersionHeader"/> header of each response. Once a reported version differs from
/// <see cref="ClientVersion"/>, <see cref="IsMismatch"/> stays <see langword="true"/>: only a refresh loads the new client,
/// and a rolling deployment that briefly serves the previous version again should not hide the mismatch.
/// </para>
/// <para>
/// The monitor is registered as a singleton. <c>IHttpClientFactory</c> creates message handlers in their own scope, so a
/// scoped monitor would not be the instance a component receives.
/// </para>
/// </remarks>
public class ApplicationVersionMonitor
{
    private readonly Lock _lock = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicationVersionMonitor"/> class.
    /// </summary>
    /// <param name="environmentOptions">The environment options that supply the version of the client.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="environmentOptions"/> is <see langword="null"/>.</exception>
    public ApplicationVersionMonitor(IOptions<EnvironmentOptions> environmentOptions)
    {
        ArgumentNullException.ThrowIfNull(environmentOptions);

        ClientVersion = environmentOptions.Value.ApplicationVersion;
    }

    /// <summary>
    /// Occurs when a server version that differs from <see cref="ClientVersion"/> is first reported, and again when a
    /// later server version differs from the previous one.
    /// </summary>
    /// <remarks>
    /// The event can be raised from any thread. A component that handles it should call
    /// <c>InvokeAsync(StateHasChanged)</c> to render.
    /// </remarks>
    public event EventHandler? MismatchDetected;

    /// <summary>
    /// Gets the version of the application the client is running.
    /// </summary>
    /// <value>
    /// <see cref="EnvironmentOptions.ApplicationVersion"/> of the client, or <see langword="null"/> when it is not known,
    /// in which case no mismatch is detected.
    /// </value>
    public string? ClientVersion { get; }

    /// <summary>
    /// Gets the latest server version that differs from <see cref="ClientVersion"/>.
    /// </summary>
    /// <value>
    /// The server version, or <see langword="null"/> while no mismatch has been detected.
    /// </value>
    public string? ServerVersion { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the server reported a version that differs from <see cref="ClientVersion"/>.
    /// </summary>
    /// <value>
    /// <see langword="true"/> once a mismatch has been detected; it does not reset, since only a refresh loads the new client.
    /// </value>
    public bool IsMismatch { get; private set; }

    /// <summary>
    /// Reports the version of the application the server is running.
    /// </summary>
    /// <param name="serverVersion">The server version, or <see langword="null"/> when the response did not include one.</param>
    /// <remarks>
    /// A <see langword="null"/> or empty version is ignored, as are all versions when <see cref="ClientVersion"/> is not known.
    /// </remarks>
    public void ReportServerVersion(string? serverVersion)
    {
        // either side unknown, nothing to compare
        if (string.IsNullOrEmpty(ClientVersion) || string.IsNullOrEmpty(serverVersion))
            return;

        // the server runs a version this client can work with
        if (IsCompatible(ClientVersion, serverVersion))
            return;

        lock (_lock)
        {
            // already reported, nothing changed
            if (IsMismatch && string.Equals(ServerVersion, serverVersion, StringComparison.Ordinal))
                return;

            ServerVersion = serverVersion;
            IsMismatch = true;
        }

        // raise outside the lock, handlers may take time or call back into the monitor
        MismatchDetected?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Determines whether the client can keep working with a server running the specified version.
    /// </summary>
    /// <param name="clientVersion">The version of the client.</param>
    /// <param name="serverVersion">The version of the server.</param>
    /// <returns>
    /// <see langword="true"/> when the versions are compatible; otherwise <see langword="false"/>. The default
    /// implementation requires the versions to be equal using an ordinal comparison.
    /// </returns>
    /// <remarks>
    /// Override to relax the comparison, for example to ignore build metadata after a <c>+</c> or to compare only the
    /// major and minor version, and register the derived monitor as the <see cref="ApplicationVersionMonitor"/> singleton.
    /// </remarks>
    protected virtual bool IsCompatible(string clientVersion, string serverVersion)
        => string.Equals(clientVersion, serverVersion, StringComparison.Ordinal);
}

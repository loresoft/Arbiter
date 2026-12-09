using System.Globalization;

using Arbiter.Dispatcher.Client;

using Microsoft.AspNetCore.Components;

namespace Arbiter.Components;

/// <summary>
/// Displays a small pill button asking the user to refresh the browser when a new version of the application has been deployed.
/// </summary>
/// <remarks>
/// <para>
/// A Blazor WebAssembly client keeps running the version it was loaded with until the browser is refreshed. The component
/// renders nothing until <see cref="ApplicationVersionMonitor"/> detects that the server runs a different version, then
/// renders a pill button with an up arrow icon and a message that reloads the page when clicked. The page is never reloaded
/// automatically, so the user can save their work first.
/// </para>
/// <para>
/// The pill is only rendered when the component runs in the browser. In Interactive Server rendering a refresh would not
/// change the code that runs, and the reconnect UI already handles the lost circuit after a deployment.
/// </para>
/// <para>
/// Place the component where it is rendered interactively with WebAssembly, such as the application bar of an application
/// with global WebAssembly or Auto interactivity. A component rendered statically on the server does not update.
/// </para>
/// <para>
/// The default pill is styled by the component's scoped stylesheet and does not need a CSS framework. Its default colors match
/// the Bootstrap warning alert. Its colors can be
/// changed with the <c>--arbiter-update-pill-*</c> CSS custom properties. Set the <c>class</c> attribute to add classes to the
/// pill, or provide <see cref="ChildContent"/> to render custom markup.
/// </para>
/// </remarks>
/// <example>
/// <para>Render the default pill in the application bar:</para>
/// <code language="razor">
/// &lt;ApplicationUpdateAlert /&gt;
/// </code>
/// <para>Render custom markup with the template context:</para>
/// <code language="razor">
/// &lt;ApplicationUpdateAlert Context="update"&gt;
///     &lt;div class="alert alert-info"&gt;
///         Version @update.ServerVersion is available.
///         &lt;button class="btn btn-primary" @onclick="update.Refresh"&gt;Refresh&lt;/button&gt;
///     &lt;/div&gt;
/// &lt;/ApplicationUpdateAlert&gt;
/// </code>
/// </example>
public partial class ApplicationUpdateAlert : ComponentBase, IDisposable
{
    private const string DefaultClass = "arbiter-update-pill";
    private const string IconOnlyClass = "arbiter-update-pill-icon-only";

    private bool _subscribed;

    /// <summary>
    /// Gets or sets the monitor that detects when the server runs a different version of the application.
    /// </summary>
    [Inject]
    public required ApplicationVersionMonitor VersionMonitor { get; set; }

    /// <summary>
    /// Gets or sets the navigation manager used to reload the browser.
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    /// <summary>
    /// Gets or sets the template rendered in place of the default pill when a new version is available.
    /// </summary>
    [Parameter]
    public RenderFragment<ApplicationUpdateContext>? ChildContent { get; set; }

    /// <summary>
    /// Gets or sets the message displayed by the default pill button after the icon.
    /// </summary>
    /// <remarks>
    /// When the message is <see langword="null"/> or white space, only the icon is displayed and <see cref="Title"/> is used
    /// as the accessible label of the button.
    /// </remarks>
    [Parameter]
    public string? Message { get; set; } = "Update Available";

    /// <summary>
    /// Gets or sets the tooltip displayed when hovering over the default pill button.
    /// </summary>
    [Parameter]
    public string Title { get; set; } = "A new version of the application is available. Refresh the page to update.";

    /// <summary>
    /// Gets or sets additional attributes applied to the default pill button.
    /// </summary>
    /// <remarks>
    /// A <c>class</c> attribute is added to the default <c>arbiter-update-pill</c> class instead of replacing it.
    /// </remarks>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <summary>
    /// Gets a value indicating whether the alert can be rendered, which is when the component runs in the browser.
    /// </summary>
    protected virtual bool CanRefresh => OperatingSystem.IsBrowser();

    /// <summary>
    /// Reloads the browser so it loads the version of the application the server is running.
    /// </summary>
    public void Refresh() => Navigation.Refresh(forceReload: true);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        VersionMonitor.MismatchDetected += HandleMismatchDetected;
        _subscribed = true;
    }

    private bool IsVisible => CanRefresh && VersionMonitor.IsMismatch;

    private bool HasMessage => !string.IsNullOrWhiteSpace(Message);

    private string CssClass
    {
        get
        {
            var defaultClass = HasMessage ? DefaultClass : $"{DefaultClass} {IconOnlyClass}";

            if (AdditionalAttributes?.TryGetValue("class", out var value) != true)
                return defaultClass;

            var additional = Convert.ToString(value, CultureInfo.InvariantCulture);
            return string.IsNullOrWhiteSpace(additional) ? defaultClass : $"{defaultClass} {additional}";
        }
    }

    private ApplicationUpdateContext CreateContext()
        => new(VersionMonitor.ClientVersion, VersionMonitor.ServerVersion, Refresh);

    /// <summary>
    /// Releases the subscription to <see cref="ApplicationVersionMonitor.MismatchDetected"/>.
    /// </summary>
    /// <param name="disposing"><see langword="true"/> when called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing || !_subscribed)
            return;

        VersionMonitor.MismatchDetected -= HandleMismatchDetected;
        _subscribed = false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    // the monitor raises the event from the thread that received the response
    private void HandleMismatchDetected(object? sender, EventArgs e)
        => _ = InvokeAsync(StateHasChanged);
}

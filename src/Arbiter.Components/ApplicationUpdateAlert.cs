using Arbiter.Dispatcher.Client;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace Arbiter.Components;

/// <summary>
/// Displays an alert asking the user to refresh the browser when a new version of the application has been deployed.
/// </summary>
/// <remarks>
/// <para>
/// A Blazor WebAssembly client keeps running the version it was loaded with until the browser is refreshed. The component
/// renders nothing until <see cref="ApplicationVersionMonitor"/> detects that the server runs a different version, then
/// renders an alert with a button that reloads the page. The page is never reloaded automatically, so the user can save
/// their work first.
/// </para>
/// <para>
/// The alert is only rendered when the component runs in the browser. In Interactive Server rendering a refresh would not
/// change the code that runs, and the reconnect UI already handles the lost circuit after a deployment.
/// </para>
/// <para>
/// Place the component where it is rendered interactively with WebAssembly, such as the main layout of an application
/// with global WebAssembly or Auto interactivity. A component rendered statically on the server does not update.
/// </para>
/// <para>
/// The default markup uses Bootstrap alert and button classes. Set the <c>class</c> attribute to replace the alert
/// classes, or provide <see cref="ChildContent"/> to render custom markup.
/// </para>
/// </remarks>
/// <example>
/// <para>Render the default alert in the main layout:</para>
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
public class ApplicationUpdateAlert : ComponentBase, IDisposable
{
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
    /// Gets or sets the template rendered in place of the default alert when a new version is available.
    /// </summary>
    [Parameter]
    public RenderFragment<ApplicationUpdateContext>? ChildContent { get; set; }

    /// <summary>
    /// Gets or sets the message displayed by the default alert.
    /// </summary>
    [Parameter]
    public string Message { get; set; } = "A new version is available.";

    /// <summary>
    /// Gets or sets the text of the refresh button displayed by the default alert.
    /// </summary>
    [Parameter]
    public string RefreshText { get; set; } = "Refresh";

    /// <summary>
    /// Gets or sets additional attributes applied to the element of the default alert.
    /// </summary>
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

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (!CanRefresh || !VersionMonitor.IsMismatch)
            return;

        if (ChildContent is not null)
        {
            var context = new ApplicationUpdateContext(VersionMonitor.ClientVersion, VersionMonitor.ServerVersion, Refresh);
            builder.AddContent(0, ChildContent(context));
            return;
        }

        builder.OpenElement(1, "div");
        builder.AddAttribute(2, "class", "alert alert-warning d-flex align-items-center");
        builder.AddAttribute(3, "role", "alert");
        builder.AddMultipleAttributes(4, AdditionalAttributes);

        builder.OpenElement(5, "span");
        builder.AddAttribute(6, "class", "me-2");
        builder.AddContent(7, Message);
        builder.CloseElement();

        builder.OpenElement(8, "button");
        builder.AddAttribute(9, "type", "button");
        builder.AddAttribute(10, "class", "btn btn-sm btn-warning");
        builder.AddAttribute(11, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, Refresh));
        builder.AddContent(12, RefreshText);
        builder.CloseElement();

        builder.CloseElement();
    }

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

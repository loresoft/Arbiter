---
title: Component Services
description: Notification, principal, and base address services provided by Arbiter.Components
---

# Component Services

`Arbiter.Components` registers a small set of services through `AddArbiterComponents`. This page covers the notification service, the principal component base and data service, and the base address resolver.

## Notification service

`INotificationService` displays short-lived, non-blocking notification messages. Messages are queued immediately and shown as toasts through `IToaster`; warnings and errors are also logged. Inject `INotificationService` into a component and call the appropriate method.

| Method                            | Description                               |
| :-------------------------------- | :---------------------------------------- |
| `ShowInformation(message)`        | Displays an informational message         |
| `ShowSuccess(message)`            | Displays a success message                |
| `ShowWarning(message)`            | Displays a warning message                |
| `ShowWarning(exception, message)` | Logs the exception and displays a warning |
| `ShowError(message)`              | Displays an error message                 |
| `ShowError(exception, message)`   | Logs the exception and displays an error  |
| `Clear()`                         | Dismisses all displayed notifications     |

A common pattern surfaces exceptions from a `try`/`catch` block. This example is adapted from `samples/EntityFramework/src/Tracker.Client/Components/EntitySelect.razor`:

```csharp
[Inject]
public required INotificationService Notification { get; set; }

protected async Task<IReadOnlyList<TModel>> LoadData()
{
    try
    {
        var query = new EntityQuery { Filter = Filter };
        query.AddSort(Sort ?? TModel.SortField());

        var result = await DataService.Page<TModel>(query, CacheTime);
        return result?.Data ?? [];
    }
    catch (Exception ex)
    {
        Notification.ShowError(ex);
        return [];
    }
    finally
    {
        await InvokeAsync(StateHasChanged);
    }
}
```

`ShowError` also accepts a plain string for validation-style messages:

```csharp
if (SecurityKeyId == 0)
{
    Notification.ShowError("Please select a security key.");
    return;
}
```

### Notification options

`NotificationServiceOptions` configures how notifications are displayed. Set them through the `AddArbiterComponents` overload — see [Components Overview](overview.md#configuring-notification-options).

| Option                 | Default      | Description                                                                                  |
| :--------------------- | :----------- | :------------------------------------------------------------------------------------------- |
| `ShowExceptionDetails` | `false`      | When `true`, includes full exception messages in error toasts. Intended for development only |
| `ErrorMessage`         | —            | The default message shown for errors when details are hidden                                 |
| `WarningMessage`       | —            | The default message shown for warnings                                                       |
| `WarningTimeout`       | `15` seconds | How long a warning notification is displayed                                                 |
| `ErrorTimeout`         | `30` seconds | How long an error notification is displayed                                                  |

## Principal component base

`PrincipalComponentBase` is the base component for pages that need the current user, claims, roles, or authorization policies. It reads from the cascading `AuthenticationState`, so the authentication and authorization services must be registered — see [Components Overview](overview.md#authentication-state).

The concrete page components (`ViewPageBase`, `EditPageBase`, and the list bases) already derive from `PrincipalComponentBase`, so their pages have access to the current user without additional setup. Inherit from it directly for custom pages that are not one of the standard patterns:

```razor
@page "/logging"

@inherits PrincipalComponentBase

@code {
    [Inject]
    public required INotificationService Notification { get; set; }

    [Inject]
    public required IDispatcher Dispatcher { get; set; }

    protected virtual async ValueTask<DataResult<LogRecord>> LoadData(DataRequest request)
    {
        try
        {
            var command = new LogRecordQuery
            {
                PageSize = request.PageSize,
                ContinuationToken = request.ContinuationToken
            };

            var results = await Dispatcher.Send(command);
            return new DataResult<LogRecord>(results?.Data ?? []);
        }
        catch (Exception ex)
        {
            Notification.ShowError(ex);
            return new DataResult<LogRecord>([]);
        }
    }
}
```

Custom base components can also extend `PrincipalComponentBase` to share behavior across a set of pages while retaining access to the current principal.

## Principal data service

`PrincipalDataService` extends `DispatcherDataService` and resolves the current user from the Blazor authentication state, preferring the cascaded authentication state task and falling back to the authentication state provider. `AddArbiterComponents` registers it as the `IDispatcherDataService` implementation, so commands and queries sent through the data service carry the current principal. No page-level code is required to use it.

## Base address resolver

`BaseAddressResolver` implements `IBaseAddressResolver` and resolves the Blazor application base address, preferring the `NavigationManager` base URI and falling back to configuration. The configuration key is `BaseAddress`. `AddArbiterComponents` registers it automatically; it is used internally when a component or service needs the application base address.

## Application update alert

A Blazor WebAssembly client keeps running the version it was loaded with until the browser is refreshed. `ApplicationUpdateAlert` asks the user to refresh when a new version of the application has been deployed. It renders nothing until the `ApplicationVersionMonitor` registered by the dispatcher detects that the server returned a different version, then renders a small pill button with an up arrow icon and a message that reloads the page when clicked. The monitor only receives server versions when the WebAssembly dispatcher opts in with `AddApplicationVersionHandler()`; without it the pill never shows. See [Detecting a new deployment](../dispatcher/client.md#detecting-a-new-deployment) for how to opt in and how the versions are compared.

The pill is an inline element sized to fit in an application bar. Place it in the navigation bar of the layout, outside any section that collapses on small screens:

```razor
<nav class="navbar">
    <a class="navbar-brand" href="/">Tracker</a>

    <ApplicationUpdateAlert />

    <!-- navigation menu -->
</nav>
```

The pill is styled by the component's scoped stylesheet, which Blazor includes in the `{APP}.styles.css` bundle of the application, so it does not need Bootstrap or another CSS framework. Its default colors match the Bootstrap warning alert. Change the colors with CSS custom properties set on the pill or any ancestor:

```css
:root {
    --arbiter-update-pill-color: #1e3a8a;
    --arbiter-update-pill-background: #eff6ff;
    --arbiter-update-pill-border: #93c5fd;
    --arbiter-update-pill-accent: #1d4ed8;
    --arbiter-update-pill-hover-background: #dbeafe;
    --arbiter-update-pill-active-background: #bfdbfe;
}
```

The accent color is used for the up arrow icon and the keyboard focus outline.

Set `Message` to change the text after the icon, and `Title` to change the tooltip shown when hovering over the pill. Set `Message` to `null` or an empty string to show only the icon; the `Title` then labels the button for screen readers:

```razor
<ApplicationUpdateAlert Message="" />
```

A `class` attribute is added to the default `arbiter-update-pill` class, and other attributes are applied to the pill button. To render your own markup, provide a template; the context exposes `ClientVersion`, `ServerVersion`, and a `Refresh` action:

```razor
<ApplicationUpdateAlert Context="update">
    <div class="alert alert-info">
        Version @update.ServerVersion is available.
        <button class="btn btn-primary" @onclick="update.Refresh">Refresh</button>
    </div>
</ApplicationUpdateAlert>
```

Some behaviors to be aware of:

- The page is never reloaded automatically, so the user can save their work first. A forced reload does not run the unsaved changes check of edit pages.
- The pill is only rendered when the component runs in the browser. In Interactive Server rendering a refresh does not change the code that runs.
- The component must be rendered interactively with WebAssembly to update, for example in the layout of an application with global WebAssembly or Auto interactivity. A component rendered statically on the server does not update.

## Next steps

- [Component Extensions](extensions.md) — navigation, data grid, and string helpers
- [Components Overview](overview.md) — registration and configuration

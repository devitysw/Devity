# Devity.Blazor

`Devity.Blazor` contains a few reusable Blazor components built for forms and lightweight UI feedback.

## Installation

```powershell
Install-Package Devity.Blazor
```

## Setup

Add the namespace to `_Imports.razor`:

```razor
@using Devity.Blazor
```

Add the package styles to your layout or app host:

```html
<link href="_content/Devity.Blazor/devity-select.css" rel="stylesheet" />
<link href="_content/Devity.Blazor/lib.css" rel="stylesheet" />
```

`lib.css` contains the shared generated utility styles used by `DevityDialog` and `Toasts`.

Optional primary color override:

```css
:root {
    --devity-primary-color: #7c3aed;
    --devity-primary-hover-color: #6d28d9;
}
```

`DevityDialog` uses this primary color for its default submit button.

## Components

### `Name<TValue>`

`Name` renders a `<label>` from a property expression. It uses `DisplayAttribute.Name` when present and otherwise falls back to the property name.

```razor
<EditForm Model="_model">
    <Name For="() => _model.FirstName" class="form-label" />
    <InputText @bind-Value="_model.FirstName" class="form-control" />
</EditForm>

@code {
    private PersonForm _model = new();

    public sealed class PersonForm
    {
        [Display(Name = "First name")]
        public string FirstName { get; set; } = string.Empty;
    }
}
```

Notes:

- `For` is required.
- Extra HTML attributes are passed through to the rendered `<label>`.

### `DevitySelect<TValue>`

`DevitySelect` is a custom select component backed by a `Dictionary<string, TValue?>`, where the dictionary key is the text shown to the user.

```razor
<DevitySelect Items="_options"
              @bind-Value="_selectedValue"
              DefaultShowcasedText="Choose a value" />

@code {
    private Dictionary<string, Status?> _options = new()
    {
        { string.Empty, null },
        { "Success", Status.Success },
        { "Warning", Status.Warning },
        { "Error", Status.Error }
    };

    private Status? _selectedValue;

    public enum Status
    {
        Success,
        Warning,
        Error
    }
}
```

Supported parameters:

- `Items`: required options dictionary
- `Value`, `ValueChanged`, `ValueExpression`: standard bindable value parameters
- `DefaultShowcasedText`: placeholder text when nothing is selected
- `Style`: inline style applied to the root element
- `AriaLabel`: accessible name for screen readers, such as the field's label text. The selected value shown on the button doesn't name it
- `OnOpen`: callback invoked when the dropdown opens
- `OnClosed`: callback invoked after the close animation finishes
- `ConvertMethod`: optional conversion function before assigning `Value`

Styling hooks:

```css
.devity-select
.devity-select-toggle
.devity-select-value
.devity-select-arrow
.devity-select-options
.devity-select-option
.devity-select-option input
.devity-select-option label
```

### `DevityDialog`

`DevityDialog` renders a reusable modal dialog with overlay fade and panel slide animations. Reference the component and call `Show`, `Close`, `Cancel`, or `Submit` from your component code.

```razor
<DevityDialog @ref="_dialog"
              Title="Add label"
              OnSubmitAttempted="Save"
              OnCancel="Reset"
              Large>
    <EditForm Model="_model">
        <InputText @bind-Value="_model.Name" class="form-control" />
    </EditForm>
</DevityDialog>

<button type="button" @onclick="Open">Open</button>

@code {
    private DevityDialog? _dialog;
    private LabelModel _model = new();

    private async Task Open()
    {
        _model = new();

        if (_dialog is not null)
            await _dialog.Show();
    }

    private async Task Save()
    {
        if (_dialog is not null)
            await _dialog.Close();
    }

    private void Reset()
    {
        _model = new();
    }

    private sealed class LabelModel
    {
        public string Name { get; set; } = string.Empty;
    }
}
```

For inherited dialog components, use `DialogBase`:

`EditNameDialog.razor`

```razor
@inherits DialogBase

<DevityDialog @ref="Dialog"
              Title="Edit name"
              SubmitButtonText="Save"
              OnSubmitAttempted="Save">
    <EditForm Model="_model">
        <Name For="() => _model.Name" class="form-label" />
        <InputText @bind-Value="_model.Name" class="form-control" @ref="FocusElement" />
    </EditForm>
</DevityDialog>

@code {
    [Parameter]
    public EventCallback<string> OnSubmit { get; set; }

    private EditNameModel _model = new();

    public void Open(string name)
    {
        _model = new()
        {
            Name = name
        };

        base.Open();
    }

    private async Task Save()
    {
        await OnSubmit.InvokeAsync(_model.Name);

        if (Dialog is not null)
            await Dialog.Close();
    }

    private sealed class EditNameModel
    {
        public string Name { get; set; } = string.Empty;
    }
}
```

`Open()` returns at once. If opening throws (in `OnOpen`, say), the exception still reaches the nearest `ErrorBoundary`,
or else the app's unhandled error handling, like one from a lifecycle method. Use `await OpenAsync()` to handle it
yourself.

`ExamplePage.razor`

```razor
@page "/dialog-example"

<h1>Dialog example</h1>

<p>Current name: @_name</p>

<button type="button" @onclick="OpenDialog">Edit name</button>

<EditNameDialog @ref="_editNameDialog" OnSubmit="SaveName" />

@code {
    private EditNameDialog? _editNameDialog;
    private string _name = "Example";

    private void OpenDialog()
    {
        _editNameDialog?.Open(_name);
    }

    private void SaveName(string name)
    {
        _name = name;
    }
}
```

Supported parameters:

- `Title`: title text used by the default header
- `ChildContent`: required dialog body content
- `HeaderContent`, `FooterContent`, `CloseButtonContent`: optional custom regions
- `OnShown`, `OnCancel`, `OnClose`, `OnSubmitAttempted`: lifecycle callbacks
- `InvokeOnCloseBeforeAnimation`: invoke `OnClose` as the dialog starts to close instead of after its close animation
- `ShowHeader`, `ShowFooter`, `ShowCloseButton`: toggle default regions and close button
- `CloseOnOverlayClick`, `CloseOnEscape`, `SubmitOnEnter`: keyboard and overlay behavior
- `FocusFirstField`: `false` focuses the dialog itself when it opens, even when it has a field, so no caret or phone keyboard appears until the user picks a field
- `Large`, `FullWidth`, `DangerSubmit`: default layout and submit button variants
- `CancelButtonText`, `SubmitButtonText`, `CloseButtonTitle`: default control text
- `Class`: extra classes applied to the dialog panel
- `OverlayClass`: extra classes applied to the overlay
- `AnimationMilliseconds`: close animation delay before the dialog is removed
- Any other attribute (`style`, `data-*`, ...) is applied to the overlay

Focus and keyboard:

- When the dialog opens, its first field takes focus. A dialog without a field (a confirmation, say) focuses itself instead of its first button, so the `Enter` that opened it can't press one of its buttons; `Tab` moves on to them. Inputs that act like buttons (button, submit, reset, image, file) don't count as fields. With `FocusFirstField="false"` the dialog focuses itself even when it has a field.
- `Tab` and `Shift+Tab` are trapped inside the open dialog.
- `Escape` cancels the dialog when `CloseOnEscape` is `true`.
- With `SubmitOnEnter`, `Enter` in a field of the dialog's body invokes `OnSubmitAttempted`. `Enter` on a button, link, file picker or list option does only what that control does, and `Enter` on the dialog itself does nothing. In a textarea or editable text, `Enter` starts a new line and `Ctrl+Enter` (`Cmd+Enter`) submits. If the dialog is still open after the submit (the input was refused, the save failed), the field gets focus back, so typing goes on there.
- When the dialog closes, focus goes back to what had it when the dialog opened, usually the button that opened it. If that element is gone or hidden, focus goes to the dialog underneath, so `Escape` still works there. If focus has already moved out of the dialog, it is left where it is.
- Keys pressed in the dialog don't reach `@onkeydown` handlers around it, so one `Escape` in a dialog inside another dialog closes only the inner one.
- Calling `Show()` during the close animation keeps the dialog open, and calling `Close()` while it opens closes it: the last call wins, and `OnClose` runs once.
- `Show()` also works while the page prerenders (called from `OnInitializedAsync` or `OnParametersSetAsync`, say): the dialog renders open without calling into the page, which prerendering doesn't allow.

The dialog loads `_content/Devity.Blazor/devity-dialog.js` itself the first time it opens, so there is nothing to add to the host page.

Styling hooks:

```css
.devity-dialog-overlay
.devity-dialog-panel
.devity-dialog-header
.devity-dialog-title
.devity-dialog-body
.devity-dialog-footer
.devity-dialog-close-button
.devity-dialog-cancel-button
.devity-dialog-submit-button
.devity-dialog-submit-button-danger
```

Override those classes in your app stylesheet for app-specific spacing, buttons, widths, colors, or stacking behavior such as `z-index`. For colors, sizes and stacking, the custom properties below are usually enough.

CSS custom properties. Each one is read with its default as the fallback, so set only what you change. You can set them on `:root`, on your own `.dark` class, on a container, or on one dialog through `OverlayClass` or `style`:

| Property | Default | Styles |
| --- | --- | --- |
| `--devity-dialog-z-index` | `1050` | Overlay stacking order |
| `--devity-dialog-overlay-background` | `rgb(0 0 0 / 40%)` | Overlay behind the open dialog |
| `--devity-dialog-max-width` | `32rem` | Panel width |
| `--devity-dialog-large-max-width` | `48rem` | Panel width with `Large` |
| `--devity-dialog-radius` | `0.5rem` | Panel corners |
| `--devity-dialog-hidden-transform` | `translateY(500%)` | Panel while opening and closing |
| `--devity-dialog-shown-transform` | `none` | Panel while open |
| `--devity-dialog-background` | white | Panel background |
| `--devity-dialog-color` | inherited from the page | Panel text |
| `--devity-dialog-divider-color` | gray 200 | Lines between header, body and footer |
| `--devity-dialog-title-color` | gray 900 | Title |
| `--devity-dialog-close-color` | gray 500 | Close button |
| `--devity-dialog-close-hover-background` | gray 100 | Close button on hover and keyboard focus |
| `--devity-dialog-close-hover-color` | gray 900 | Close button on hover and keyboard focus |
| `--devity-dialog-cancel-background` | gray 100 | Cancel button |
| `--devity-dialog-cancel-color` | gray 900 | Cancel button text |
| `--devity-dialog-cancel-hover-background` | gray 200 | Cancel button on hover |
| `--devity-dialog-submit-background` | `--devity-primary-color` | Submit button |
| `--devity-dialog-submit-color` | white | Submit button text |
| `--devity-dialog-submit-hover-background` | `--devity-primary-hover-color` | Submit button on hover |
| `--devity-dialog-danger-background` | red 600 | Submit button with `DangerSubmit` |
| `--devity-dialog-danger-hover-background` | red 700 | Submit button with `DangerSubmit`, on hover |
| `--devity-dialog-danger-color` | `--devity-dialog-submit-color` | Submit button text with `DangerSubmit` |
| `--devity-dialog-spinner-color` | `#fff` | Spinner shown while `OnSubmitAttempted` runs |

Dark mode: put the ready-made `devity-dark` class on `<html>`, on a container, or on one dialog's `OverlayClass`. Your own rules for the same element win over it, so you can change single values:

```html
<html class="devity-dark">
```

To use your own palette, set the properties under your app's dark class, or under `prefers-color-scheme` to follow the system:

```css
.dark {
    --devity-dialog-overlay-background: rgb(15 23 42 / 70%);
    --devity-dialog-background: #18181b;
    --devity-dialog-color: #e4e4e7;
    --devity-dialog-divider-color: #3f3f46;
    --devity-dialog-title-color: #fafafa;
    --devity-dialog-close-color: #a1a1aa;
    --devity-dialog-close-hover-background: #27272a;
    --devity-dialog-close-hover-color: #fafafa;
    --devity-dialog-cancel-background: #27272a;
    --devity-dialog-cancel-color: #e4e4e7;
    --devity-dialog-cancel-hover-background: #3f3f46;
}

@media (prefers-color-scheme: dark) {
    :root {
        --devity-dialog-background: #18181b;
        /* ... */
    }
}
```

Stacked dialogs: a dialog opened from a button inside another one paints on top when it comes later in the markup. When it comes earlier, give it a higher z-index:

```razor
<DevityDialog @ref="_confirmDelete" Title="Delete the card?" DangerSubmit
              style="--devity-dialog-z-index: 1060">
    ...
</DevityDialog>
```

Dialogs inside a dialog: a dialog can also be rendered inside another dialog's `ChildContent`. The open panel has no transform, so the inner dialog covers the whole page. The panel is `position: relative`, so absolutely positioned content is still placed and clipped against it. A `--devity-dialog-shown-transform` other than `none` clips an inner dialog to the panel again.

Accessible name: the dialog is labelled by its title. Without the default header (`ShowHeader="false"` or `HeaderContent`), `Title` becomes its `aria-label`.

### `FocusTrap`

`FocusTrap` keeps keyboard focus inside its content while `Active` is `true`. It is used by `DevityDialog`, but can also wrap custom popovers, drawers, or other modal UI.

```razor
<FocusTrap Active="_open" Class="my-overlay">
    <div class="my-panel">
        <button type="button">First action</button>
        <button type="button">Second action</button>
    </div>
</FocusTrap>
```

Supported parameters:

- `ChildContent`: required trapped content
- `Active`: enables or disables the trap
- `FocusOnActivate`: when activated, focuses the first field, or else `FocusTarget`, never the first button or link. Inputs that act like buttons (button, submit, reset, image, file) don't count as fields. Defaults to `true`.
- `FocusFirstField`: with `FocusOnActivate`, `false` focuses `FocusTarget` straight away even when there is a field. Defaults to `true`.
- `FocusTarget`: the element that takes focus for the trap when there is no field, or nothing to `Tab` to, such as a panel with `tabindex="-1"`. `Shift+Tab` from it wraps to the last focusable element. Defaults to the container.
- `Class`: classes applied to the trap container
- `TabIndex`: trap container tabindex, defaults to `-1`
- Any other attribute is applied to the trap container

Key presses inside the trap don't reach the `@onkeydown` handlers of elements around it, so `Escape` in a dialog inside another dialog doesn't also close the outer one.

### `Toasts`

`Toasts` renders temporary notifications with built-in success, info, warning, and error styles.

Add the component near the root of your layout and cascade it to descendants:

```razor
<Toasts @ref="_toasts" />

<CascadingValue Value="_toasts" Name="Toasts">
    @Body
</CascadingValue>

@code {
    private Toasts? _toasts;

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender)
        {
            StateHasChanged();
        }
    }
}
```

Use it from a child component:

```razor
<button @onclick="ShowToast">Show toast</button>

@code {
    [CascadingParameter(Name = "Toasts")]
    public Toasts Toasts { get; set; } = null!;

    private void ShowToast()
    {
        Toasts.RunToast(new Toasts.Toast(
            "Saved successfully.",
            Toasts.ToastType.Success,
            3000));
    }
}
```

Available types:

- `Toasts.ToastType.Success`
- `Toasts.ToastType.Info`
- `Toasts.ToastType.Warning`
- `Toasts.ToastType.Error`

`RunToast` can be called from any thread, for example from events raised by another user's circuit.

The built-in look renders `Toast.Text` as HTML, so escape anything that comes from users before passing it in.

#### Custom look and placement

To match your app's design, give `Toasts` a `ToastTemplate`. The component still queues, times, dismisses and animates the toasts; the template only decides how each one looks. `ContainerClass` replaces the default fixed bottom-right stack, for example with `contents` to let the toasts flow into a container of your own:

```razor
<div class="fixed top-20 right-4 flex w-80 flex-col gap-2">
    <Toasts @ref="_toasts" ContainerClass="contents">
        <ToastTemplate>
            <div class="my-toast">
                @context.Toast.Text
                <button type="button" @onclick="context.Dismiss">Close</button>
            </div>
        </ToastTemplate>
    </Toasts>
</div>
```

The template gets a `Toasts.ToastContext` with:

- `Toast`: the toast being shown
- `State`: `Entering` (just added), `Shown`, or `Leaving` (hidden, removed after `LeaveDurationMilliseconds`)
- `Dismiss`: hides the toast now

Text written as `@context.Toast.Text` is shown as plain text, so it is safe for user input.

#### Motion

Toasts slide in from the right and slide back out when they hide, with or without a template. Each toast's element has the `devity-toast` class and a `data-state` attribute (`Entering`, `Shown`, `Leaving`). With a template, `Toasts` wraps every toast in that element. To slide from somewhere else, override where a hidden toast sits:

```css
.devity-toast {
    --devity-toast-hidden: translateY(1rem) scale(0.95);
}
```

With `prefers-reduced-motion`, toasts don't slide and just fade out. To animate toasts yourself, set `AnimateTemplate="false"`: the template is then rendered without the wrapper, and `context.State` tells you when to play your own animations.

#### Swipe to dismiss

A toast can be swiped away with a finger, or dragged away with the mouse: it follows the pointer and goes once it has moved about a third of its width, or after a quick flick; otherwise it snaps back. Presses that start on a button, link or field are left alone, so those still work. By default toasts go left or right. `SwipeToDismiss` picks the directions, and `SwipeDirections.None` turns swiping off (the script isn't loaded then):

```razor
<Toasts SwipeToDismiss="Toasts.SwipeDirections.Horizontal | Toasts.SwipeDirections.Up" />
```

To change the directions per screen size, set `--devity-toast-swipe` on the toasts or anything around them, as words from `left right up down` (or `none`). It wins over the parameter. For toasts at the top of a phone screen and bottom right elsewhere:

```css
.my-toasts { --devity-toast-swipe: left right up; --devity-toast-hidden: translateY(calc(-100% - 5rem)); }

@media (width >= 40rem) {
    .my-toasts { --devity-toast-swipe: left right; --devity-toast-hidden: translateX(calc(100% + 2rem)); }
}
```

Every swipeable toast's element carries `data-devity-toast` with the toast's id. With `AnimateTemplate="false"` there is no wrapper, so put `data-devity-toast="@context.Toast.Id"` on your template's outer element to make it swipeable.

Parameters:

- `ToastTemplate`: renders each toast in place of the built-in look
- `ContainerClass`: classes for the element holding the toasts, replacing the default fixed bottom-right stack
- `AnimateTemplate`: wraps template toasts in the built-in motion, defaults to `true`
- `LeaveDurationMilliseconds`: how long the slide in and out takes; a hidden toast stays rendered this long. Defaults to `500`
- `SwipeToDismiss`: where toasts can be swiped to dismiss them, defaults to `SwipeDirections.Horizontal`; `None` turns it off

### Reconnecting: `DevityReconnectModal`

Built for blue/green deploys, where every deploy drops every circuit. Devity owns the behaviour; the app keeps its
look (no CSS ships, except `outline: none` on the dialog: it takes focus when it opens, and nothing in it can be
clicked). Put it in `App.razor` in place of the template's `ReconnectModal`:

```razor
<DevityReconnectModal Context="text">
    <div class="my-reconnect-box">
        <p data-devity-reconnect-for="reconnecting">@text.Reconnecting</p>
        <p data-devity-reconnect-for="reloading">@text.Reloading</p>
        <p data-devity-reconnect-for="paused">@text.Paused</p>
        <p data-devity-reconnect-for="waiting">@text.WaitingForServer</p>
    </div>
</DevityReconnectModal>
```

- nothing shows for the first 2 s (`QuietMilliseconds`): most deploy reconnects finish within it;
- the server no longer has the circuit: `Blazor.resumeCircuit()`, else the page reloads itself;
- the server does not answer: it polls `_blazor/initializers` with backoff, never gives up, then reconnects or
  reloads. No Retry button is needed anywhere.

It renders the `<dialog id="components-reconnect-modal" class="devity-reconnect">` the framework needs and sets
`data-state` (`connected`, `quiet`, `reconnecting`, `reloading`, `paused`, `waiting`) on it. Elements marked
`data-devity-reconnect-for="…"` (space-separated states) are hidden in the other states. The circuit is gone while
these apply, so they are set by Devity.Blazor's JS initializer, not by rendering; that initializer does nothing on a
page without the component. Texts come in Slovak and English; `ReconnectingText` etc. replace them.

The initializer is still loaded on every page of an app that references Devity.Blazor: `blazor.web.js` imports each
package's `*.lib.module.js` before it starts, and does not start at all if an import fails. An app that ships its own
build of `blazor.web.js` without dynamic `import()` (ChurchApp's copy for old TVs) has to let that import resolve to
nothing, or Blazor never starts there.

The dialog itself is rendered by Devity, so style it from a global stylesheet (`#components-reconnect-modal`),
not from a scoped `.razor.css`.

### Errors: `DevityErrorBoundary` and `DevityErrorInfo`

Wrap each layout's `@Body`, so a failing component shows the app's markup instead of ending the circuit:

```razor
<DevityErrorBoundary>
    <ChildContent>@Body</ChildContent>
    <ErrorTemplate Context="error">
        <p>@error.Message (@error.ErrorId)</p>
        <button @onclick="error.Recover">@error.TryAgainText</button>
    </ErrorTemplate>
</DevityErrorBoundary>
```

It recovers when the user navigates elsewhere, and logs the exception at Error with the id shown to the user (so
Nexlo reports it), except exceptions that only mean the browser went away (`NexloCircuitErrors.IsCircuitClosed` from Nexlo.Client, the same rules Nexlo reporting uses).
`error.Exception` is set in Development only.

The app's `/Error` page keeps its design and takes the request id and texts from `DevityErrorInfo`:

```razor
<DevityErrorInfo Context="info">
    <h1>@info.Title</h1>
    <p>@info.Message</p>
    <code>@info.RequestId</code>
</DevityErrorInfo>
```

## Local stylesheet build

When developing this package locally, rebuild the generated stylesheet after changing `app.css`:

```bash
npm install
npm run build:css
```

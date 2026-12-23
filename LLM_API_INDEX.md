# Devity API Index (LLM-ready)

Quick-reference surface of the shared Devity libraries — names and signatures only, so an LLM can
check "does this already exist?" without grepping the source. Read the actual file under each
project (path given) only if you need real implementation details or plan to use/modify it.

Update this file whenever a public member is added, renamed, or removed in any project below.

## Devity.Blazor — shared UI components

- **`DevityDialog`** (`Devity.Blazor/DevityDialog.razor`) — modal dialog.
  Parameters: `Id`, `Title`, `ChildContent`, `HeaderContent`, `FooterContent`,
  `CloseButtonContent`, `OnCancel`, `OnSubmitAttempted`, `OnClose`, `OnShown`, `ShowHeader`,
  `ShowFooter`, `ShowCloseButton`, `CloseOnOverlayClick`, `CloseOnEscape`, `SubmitOnEnter`,
  `Large`, `FullWidth`, `DangerSubmit`, `CancelButtonText`, `SubmitButtonText`,
  `CloseButtonTitle`, `OverlayClass`, `Class`, `AnimationMilliseconds`, `InvokeOnCloseBeforeAnimation`
  (`OnClose` before the close animation, not after), `FocusFirstField` (default `true`; `false` focuses the panel
  on open even with a field); other attributes go on the overlay.
  Built-in behaviour: focus returns to the opener on close (else to the dialog underneath); a dialog with no field
  focuses its panel; keys don't propagate out of the dialog; `SubmitOnEnter` submits only from a body field
  (textarea Enter = new line, Ctrl/Cmd+Enter submits; the field gets focus back if the dialog stays open); the last
  of overlapping `Show()`/`Close()` calls wins; `Show()` works while prerendering (no script calls then).
  Methods: `Show()`, `Close()`, `Cancel()`, `Submit()` (all `Task`); `SubmitFromEnterInField()` is the
  `[JSInvokable]` callback of `wwwroot/devity-dialog.js`, not for app code. `@implements IAsyncDisposable`.
  CSS custom properties (`Devity.Blazor/app.css`, defaults = the var() fallbacks): `--devity-dialog-` +
  `z-index`, `overlay-background`, `max-width`, `large-max-width`, `radius`, `hidden-transform`,
  `shown-transform`, `background`, `color`, `divider-color`, `title-color`, `close-color`,
  `close-hover-background`, `close-hover-color`, `cancel-background`, `cancel-color`,
  `cancel-hover-background`, `submit-background`, `submit-color`, `submit-hover-background`,
  `danger-background`, `danger-hover-background`, `danger-color`, `spinner-color`. Class `.devity-dark` is a
  ready-made dark set.
- **`DialogBase`** (`Devity.Blazor/DialogBase.razor`) — base class to inherit for a component that
  wraps/drives a `DevityDialog`. Members: `Open()`, `OpenAsync()` (calls `OnOpen()`, renders the component so the
  dialog opens with what `OnOpen` set, shows it, then focuses `FocusElement`:
  `InputText`/`InputTextArea`/`ElementReference`), overridable `OnOpen()`. `Open()` doesn't wait, but an exception
  from opening goes to the nearest ErrorBoundary or the app's unhandled error handling (not a JSDisconnectedException).
- **`DevitySelect<TValue>`** (`Devity.Blazor/DevitySelect.razor`) — generic searchable select bound
  like a normal Blazor input. Parameters: `Items` (`Dictionary<string, TValue?>`), `Value`,
  `ValueChanged`, `ValueExpression`, `ConvertMethod`, `DefaultShowcasedText`, `Style`, `AriaLabel`
  (the combobox's accessible name), `OnOpen`, `OnClosed`.
- **`FocusTrap`** (`Devity.Blazor/FocusTrap.razor`) — traps keyboard focus within `ChildContent`.
  Parameters: `ChildContent`, `Active`, `FocusOnActivate` (first field, else `FocusTarget`; never a button),
  `FocusFirstField` (default `true`; `false` focuses `FocusTarget` even with a field), `FocusTarget` (`ElementReference?`, defaults to the container), `Class`, `TabIndex`; other attributes go on
  the container. Keydown doesn't propagate out of it. Method `FocusAsync()` focuses again as on activation while
  active (content shown again by script). `@implements IAsyncDisposable`.
- **`Name<TValue>`** (`Devity.Blazor/Name.razor`) — renders a display name for a bound field via
  `For` (`Expression<Func<TValue>>`), e.g. for labels driven by data annotations.
- **`Toasts`** (`Devity.Blazor/Toasts.razor`) — toast notification host component. Nested
  `record Toast(string Text, ToastType Type = ToastType.Info, int DurationMilliseconds = 5000)`.
  Instance methods: `RunToast(Toast)`, `KillToast(Toast)`, `Hide(Toast)` (safe to call from any thread).
  Parameters: `ToastTemplate` (`RenderFragment<ToastContext>`, custom look; context is
  `record ToastContext(Toast Toast, ToastState State, Action Dismiss)` with `ToastState` `Entering`/`Shown`/`Leaving`),
  `ContainerClass` (replaces the default fixed bottom-right stack), `AnimateTemplate` (default true: wraps template
  toasts in the built-in `.devity-toast` slide; `--devity-toast-hidden` changes where they slide from),
  `LeaveDurationMilliseconds` (slide duration, default 500), `SwipeToDismiss` (`[Flags] SwipeDirections`
  `None`/`Left`/`Right`/`Up`/`Down`/`Horizontal`/`Vertical`, default `Horizontal`; script
  `wwwroot/devity-toast-swipe.js`; a toast's `--devity-toast-swipe` CSS property, e.g. `left right up` or `none`,
  overrides it; swipeable elements carry `data-devity-toast="<id>"`). `@implements IAsyncDisposable`.

## Devity.Extensions — shared C# helpers/extension methods

`Devity.Extensions/ColorExtensions.cs`
- `Color.ToCssColor()` — `rgb(R G B)`, without the alpha channel.

`Devity.Extensions/DateOnlyExtensions.cs`
- `DateOnly.ToReadableString()`

`Devity.Extensions/DateTimeExtensions.cs`
- `DateTime.ToHtmlDateString()`, `.ToHtmlString()`, `.ToReadableString()`,
  `.ToReadableStringWithTime()`
- `DateTime.GetUntilEndOfDay()`, `.GetUntilEndOfMonth()`
- `DateTime.IsWithinRange(...)`
- `DateTime.AtTime(string time)` — the date at `HH:mm`, replacing its own time of day.
- `IEnumerable<TimeSpan>.Sum()`

`Devity.Extensions/EnumExtensions.cs`
- `Enum.GetDisplayName()` — reads `[Display(Name = ...)]`.

`Devity.Extensions/JsonExtensions.cs`
- `object.ToJson(bool indented = true)`

`Devity.Extensions/NumberExtensions.cs`
- `long.ToHumanReadableSize()`

`Devity.Extensions/QueryableExtensions.cs`
- `IQueryable<TSource>.DistinctByDb<TSource, TKey>(keySelector)` — `DistinctBy` that works as pure
  `IQueryable` (EF Core-safe).

`Devity.Extensions/SearchExtensions.cs`
- `string.Has(string needle)`, `string.NormalizeForSearch()`

`Devity.Extensions/SetExtensions.cs`
- `ISet<T>.Toggle(T item)`

`Devity.Extensions/StringExtensions.cs`
- `string.Shorten(int maxLength)`, `string.ToFormattedIban()`

`Devity.Extensions/Helpers/ClassFacade.cs`
- `ClassFacade.GetPropertyHumanName(PropertyInfo)`, `ClassFacade.GetCleanType(object)`

`Devity.Extensions/Helpers/DateHelper.cs`
- `DateHelper.GetFirstDayOfMonth([DateTime])`, `.GetLastDayOfMonth([DateTime])`,
  `.DateAndTimeToDateTime(date, time)`, `.DoDateRangesIntersect(...)`

`Devity.Extensions/Helpers/JsonHelper.cs`
- `JsonHelper.INDENTED_OPTIONS` — a `JsonSerializerOptions` with `WriteIndented = true`.

`Devity.Extensions/Templates/` — simple string-template engine:
- `DevityTemplate(string bodyPath)`, `.AddKey(key, value)`, `.AddLoop(key, loop)`,
  `.AddCondition(key, bool)`
- `DevityTemplateLoop<T>(List<T>)`, `.AddKey(key, Expression<Func<T, dynamic>>)`
- `DevityTemplate.PopulateTemplate()` (extension method, in `TemplateExtensions.cs`)

## Devity.Mailing — transactional email

`Devity.Mailing/ServiceCollectionExtensions.cs`
- `IServiceCollection.AddDevityMailing<T>(ConfigurationManager)` where `T : CommonMailService` —
  reads a `"Email"` config section shaped like `MailKitOptions`.
- `IServiceCollection.AddDevityMailing<T>(MailKitOptions)` — same, options passed directly.

`Devity.Mailing/CommonMailService.cs`
- `abstract class CommonMailService(IEmailService mailService, string subjectFormat)` — inherit
  this for an app's own mail service.
- `SendEmailAsync(DevityEmail)` / `SendEmailAsync(DevityEmail, MailKitOptions)` — HTML-only send
  (the latter through a per-call SMTP account instead of the one configured at startup).
- `SendMultipartEmailAsync(DevityEmail, string plainTextMessage, IDictionary<string,string>? extraHeaders = null)` /
  `SendMultipartEmailAsync(DevityEmail, string plainTextMessage, MailKitOptions, IDictionary<string,string>? extraHeaders = null)` —
  sends a `multipart/alternative` message (HTML from `DevityEmail.Template` + the given plain-text
  body). `extraHeaders` sets raw message headers (e.g. `List-Unsubscribe`). Requires
  `Devity.NETCore.MailKit` >= 3.0.0 (TLS required with `Security`, certificates validated).

`Devity.Mailing/DevityEmail.cs`
- `DevityEmail(string emailAddress, string subjectMessage, DevityTemplate template)` —
  `.AddAttachment(path)`. Properties: `EmailAddress`, `SubjectMessage`, `Template`, `Attachments`.

## Devity.Identity — ASP.NET Core Identity account pages for Blazor

- **`AddDevityIdentity<TUser>(Action<DevityIdentityOptions>)`** on `IServiceCollection` → `IdentityBuilder`: Identity, its
  cookies, authentication state, token providers and the pages' services. **`AddDevityAccountMail<TUser>(configuration)`** on
  the builder: the built-in e-mails through Devity.Mailing. **`MapDevityIdentity<TUser>()`** on `IEndpointRouteBuilder`.
- **`DevityIdentityOptions`**: `AppName` (required), `Identity` (`IdentityOptions`), `LockoutOnFailure` (true), `Passkeys`
  (null = schema version 3), `MaxPasskeys` (100), `RegistrationOpen`, `PublicOrigin`, `Culture`, `Texts`, `TitleFormat`,
  `FormClass`, `TextClass`, `ActionsClass`, `Draw<TBlock, TComponent>()`, `RegisterWith<TInput, TFields>()`.
- **`DevityAccountPages`** (`TUser`, `Path`): renders the page for an address below `/Account`. **`RedirectToLogin`**.
- **Blocks** (`Devity.Identity.Blocks`, abstract; the app inherits and draws them): `AccountFrame`, `AccountSection`,
  `AccountField` (`Input(css)`, `Error(css)`), `AccountCheckbox` (same), `AccountButton` (`Element(css, content)`),
  `AccountStatus`, `AccountNotice`, `AccountItem`, `AccountRecoveryCodes`, `AccountAuthenticatorKey`. `*Slot` components
  (`FieldSlot`, `ButtonSlot`, ...) render the app's version.
- **Pages** (`Devity.Identity.Pages`, inheritable): `LoginPage<TUser>`, `RegisterPage<TUser, TInput>`, `EmailPage<TUser>`, ...
  on `AccountPageBase<TUser>` / `ManagePageBase<TUser>` (`CurrentUser`, `LoadAsync`).
- **Hooks**: `AccountEvents<TUser>` (`RefuseAsync`, `CreatingAsync`, `CreatedAsync`), `NewAccount<TUser>`, `RegisterInput`,
  `RegisterFields<TInput>`, `IAccountMail<TUser>` (plain links), `AccountMailer<TUser>`, `AccountTexts`, `AccountRedirects`,
  `AccountLinks`.

## Devity.Payout — payment/payout integration

`Devity.Payout/PayoutService.cs`
- `PayoutService(IConfiguration, ILogger<PayoutService>)`
- `GetTokenAsync()`
- `CreateCheckoutAsync(...)` → `PayoutCheckoutResponseDTO`
- `GetCheckoutAsync(...)` → `PayoutCheckoutDTO`
- `CreateRefundAsync(...)` → `PayoutRefundResponseDTO`
- `GetBalanceAsync()` → `PayoutBalanceResponseDTO[]`

`Devity.Payout/PayoutWebhookType.cs` — enum: `WithdrawalPaid`, `WithdrawalFailed`,
`CheckoutSucceeded`, `CheckoutExpired`, `CheckoutRefundRequest`, `CheckoutRefunded`,
`CheckoutRefundFailed`.

DTOs live under `Devity.Payout/DTOs/` (`PayoutCheckoutDTO`, `PayoutCustomerDTO`,
`PayoutProductDTO`, `PayoutRefundDTO`, `PayoutWebhookDTO`, etc.) and exceptions under
`Devity.Payout/Exceptions/` (`PayoutBalanceUnavailableException`) — check those directly for
field-level shape when actually integrating.

## Devity.Hosting — blue/green deploys (ASP.NET Core, EF Core)

- **`LiveInstance`** (`Devity.Hosting/LiveInstance.cs`) — singleton. Reads `FLEET_INSTANCE_SOCKET` /
  `FLEET_LIVE_SOCKET` (Fleet's blue/green deploys); without them always live and no locking.
  Members: `IsLive`, `IsManaged`, `WaitUntilLiveAsync(CancellationToken)`,
  `EnterJobAsync(string job, CancellationToken)` → `IAsyncDisposable` lease (waits until live and no other copy
  runs that job; file lock next to the copy's socket; use around each run of a job that must not run twice),
  static `PointsAt(link, linkTarget, instanceSocket)`. Ctor `(instanceSocket, liveSocket, lockDirectory?, pollInterval?)`.
- **`HostingExtensions`** (`Devity.Hosting/HostingExtensions.cs`) — `services.AddDevityHosting<TContext>()`
  (LiveInstance + OwnServer + database health check, returns `IHealthChecksBuilder`),
  `healthChecks.AddDevityDatabaseCheck<TContext>()`, `app.MapDevityHealthChecks()` (`/healthz`, anonymous, no rate
  limiting), const `HealthPath`.
- **`DevityRetryingExecutionStrategy`** (`Devity.Hosting/DevityRetryingExecutionStrategy.cs`) — EF Core execution
  strategy for any relational provider: retries `DbException.IsTransient`, `TimeoutException` and a connection lost in
  use (`IOException`/`SocketException` anywhere in the chain), 6 times within 30 s. Set it with
  `mysql => mysql.EnableDevityRetryOnFailure()` (extension on `RelationalDbContextOptionsBuilder`); DEVITY008 asks
  for it on every `UseMySql`.
- **`DatabaseHealthCheck<TContext>`** — `CanConnectAsync` via `IDbContextFactory<TContext>` or the scoped context.
- **`OwnServer`** (`Devity.Hosting/OwnServer.cs`) — singleton over `IServer`, for calls to the app's own server whether
  Kestrel listens on a port or a Unix socket (`http://unix:/run/fleet-apps/<app>/<colour>.sock` under blue/green).
  Members: `Address` (`OwnServerAddress`; socket first, then plain HTTP, then HTTPS; wildcard hosts as loopback; throws
  before the server has an address), `BaseUri`, `Uri(path)`, `CreateHandler()`, `CreateClient()`,
  `ConnectWebSocketAsync(Uri, CancellationToken)`. `OwnServerAddress(BaseUri, SocketPath)` with static
  `Parse(address)` and `Choose(addresses)`.

## Devity.Hosting.SignalR — the app's own hub (SignalR client)

- **`OwnServerHubConnectionExtensions`** (`Devity.Hosting.SignalR/OwnServerHubConnectionExtensions.cs`) —
  `hubConnectionBuilder.WithOwnServerUrl(OwnServer, hubPath)`: URL, HTTP handler and WebSocket factory for the
  app's own server, so every transport (WebSockets too) works over a Unix socket. Build after the app has started.

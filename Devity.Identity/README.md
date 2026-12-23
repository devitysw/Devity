# Devity.Identity

The ASP.NET Core Identity account pages for Blazor Web Apps: login, registration, forgotten password, two-factor
authentication, passkeys, external logins and account settings. The package has the pages and their behaviour; each app
draws the blocks they are made of, so it keeps its own look.

`Devity.IdentityTest` in this repository is a complete small app that uses it.

## Setup

**1. `Program.cs`**

```csharp
builder.Services.AddDevityIdentity<ApplicationUser>(o =>
    {
        o.AppName = "My app";                                  // authenticator apps and e-mails show it
        o.Identity.SignIn.RequireConfirmedAccount = true;      // o.Identity is ASP.NET Core's IdentityOptions
        o.Identity.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
        o.Draw<AccountField, MyField>();                       // the app's own blocks
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDevityAccountMail<ApplicationUser>(builder.Configuration);
...
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.MapDevityIdentity<ApplicationUser>();
```

It registers Identity, its cookies, the authentication state and the token providers, so remove the app's own
registrations of those.

**2. Two pages** say where the account pages are and which layouts they have:

```razor
@page "/Account/{*Path}"
@layout AuthLayout
@attribute [ExcludeFromInteractiveRouting]

<DevityAccountPages TUser="ApplicationUser" Path="@Path" />

@code { [Parameter] public string? Path { get; set; } }
```

```razor
@page "/Account/Manage/{*Path}"
@layout ManageLayout
@attribute [Authorize]
@attribute [ExcludeFromInteractiveRouting]

<DevityAccountPages TUser="ApplicationUser" Path="@($"Manage/{Path}")" />

@code { [Parameter] public string? Path { get; set; } }
```

**3. `Routes.razor`** can use the package's `<RedirectToLogin />` for `NotAuthorized`.

The script for passkeys loads by itself. Remove the template's `PasskeySubmit.razor.js` from `App.razor`.

## Look

A block is a component that inherits one of these and is registered with `o.Draw<TBlock, TComponent>()`. A block that
isn't replaced is plain HTML with class names starting with `account-`.

| Block | What it is |
| --- | --- |
| `AccountFrame` | A signed-out page: title, status, content, external logins, links |
| `AccountSection` | A card or heading with content on a page under `/Account/Manage` |
| `AccountField` | A text field: `@Input("css")` and `@Error("css")` render the working parts |
| `AccountCheckbox` | A checkbox, with the same two parts |
| `AccountButton` | A button or a link that looks like one: `@Element("css")` renders the right one |
| `AccountStatus` | The result of the last action |
| `AccountNotice` | Something to know before going on |
| `AccountItem` | One passkey, external login or setting with its buttons |
| `AccountRecoveryCodes` | The recovery codes |
| `AccountAuthenticatorKey` | The QR code and key for an authenticator app |

```razor
@inherits AccountField

<div class="mb-3">
    <label for="@Id">@Label</label>
    @Input("form-control")
    @Error("text-danger")
</div>
```

`FormClass`, `TextClass` and `ActionsClass` set the class of forms, paragraphs and groups of buttons. `TitleFormat` sets
the tab's title, such as `"{0} - My app"`.

## Replacing a page

A page of the app with an exact address, such as `@page "/Account/Manage/AccessTokens"` or `@page "/Account/Login"`,
wins over the package's. To change only the markup of a page, inherit it: `@inherits LoginPage<ApplicationUser>`.

## Registration

- `o.RegistrationOpen = false` closes it, also for external logins.
- `o.RegisterWith<MyInput, MyFields>()` adds fields: `MyInput : RegisterInput` holds and validates them,
  `MyFields : RegisterFields<MyInput>` draws them.
- `AccountEvents<TUser>` runs the app's code: `RefuseAsync` (an allow-list), `CreatingAsync` (copy the fields to the
  user), `CreatedAsync` (make a profile, store consents). Register it with
  `AddScoped<AccountEvents<ApplicationUser>, MyAccountEvents>()`.

## Texts

English and Slovak are built in and follow the request's UI culture; `o.Culture = "sk"` fixes one language.
`o.Texts["Log in"] = "Sign in"` replaces a single text. Validation messages and Identity's own errors are translated too.

## E-mail

The pages send through the first of these the app has registered:

1. `IAccountMail<TUser>`, whose links are plain. `AddDevityAccountMail` registers the package's own, on top of
   `Devity.Mailing` and its `Email` settings (Mailpit in Development).
2. ASP.NET Core's `IEmailSender<TUser>`, whose links are HTML-encoded, like in the template.

Without either, the pages hide what needs e-mail. If accounts must be confirmed, the app then doesn't start outside
Development. Don't register a sender that does nothing: people would be told that an e-mail was sent.

A failed send is logged, and the person can ask for the e-mail again. The page after "Forgot your password?" says the same
either way, so that it doesn't reveal who has an account.

Set `o.PublicOrigin` to the app's address, such as `https://example.com`. Without it, links use the address of the request,
which is only safe when `AllowedHosts` or the proxy accepts nothing but the app's own host names.

## Defaults worth knowing

- Wrong passwords lock the account (`o.LockoutOnFailure`), after 5 tries for 5 minutes unless `o.Identity.Lockout` says
  otherwise.
- Passkeys are on when `o.Identity.Stores.SchemaVersion` is `Version3`, which has the table for them. `o.Passkeys`
  overrides it.
- `dotnet ef` learns the schema version from the app's services. If the context is also made without them, by an
  `IDesignTimeDbContextFactory` or a test, a new migration silently drops `AspNetUserPasskeys`. Give such a context the
  options with `UseApplicationServiceProvider`.
- After logging in or out, people are only sent to addresses within the app.

## Moving from the template's pages

Addresses, form names, field names, cookies and tokens are those of the template, so signed-in users stay signed in, links
in e-mails that were already sent keep working, and during a blue/green deploy a form from one copy can be submitted to the
other. The tests pin these names.

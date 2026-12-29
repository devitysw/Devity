# Devity.Identity

What the ASP.NET Core Identity account pages of a Blazor Web App do: login, registration, forgotten password, two-factor
authentication, passkeys, external logins and account settings. The package has the behaviour and no markup. Each app
writes its own pages, as it likes, and doesn't build until they have everything they need.

`Devity.IdentityTest` in this repository is a complete small app with all the pages. Copy them to start a new app.

## Setup

**1. `Program.cs`**

```csharp
builder.Services.AddDevityIdentity<ApplicationUser>(o =>
    {
        o.AppName = "My app";                                  // authenticator apps and e-mails show it
        o.Identity.SignIn.RequireConfirmedAccount = true;      // o.Identity is ASP.NET Core's IdentityOptions
        o.Identity.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDevityAccountMail<ApplicationUser>(builder.Configuration);
...
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.MapDevityIdentity<ApplicationUser>();
```

It registers Identity, its cookies, the authentication state and the token providers, so remove the app's own
registrations of those.

**2. The pages**, one component for each address. Their folder's `_Imports.razor` has what they share:

```razor
@using Devity.Identity
@using Devity.Identity.Pages
@attribute [ExcludeFromInteractiveRouting]
@layout AuthLayout
```

**3. `Routes.razor`** can use the package's `<RedirectToLogin />` for `NotAuthorized`.

The script for passkeys loads by itself. Remove the template's `PasskeySubmit.razor.js` from `App.razor`.

## Writing a page

A page inherits its class from the package and has only markup:

```razor
@page "/Account/ForgotPassword"
@inherits ForgotPasswordPage<ApplicationUser>

<h1>Forgot your password?</h1>
<MyStatus Value="Status" />

<AccountForm For="SendForm" class="my-form">
    <label for="email">E-mail</label>
    <InputText id="email" @bind-Value="Input.Email" />
    <ValidationMessage For="() => Input.Email" />
    <button type="submit">Send the link</button>
</AccountForm>
```

- `<AccountForm For="...">` is a working form: its name, validation, antiforgery token and hidden fields. Other attributes
  go to the `<form>`. When the form doesn't apply, for example because the browser isn't remembered, it is null and
  nothing renders.
- `<PasskeyButton For="...">` logs in with a passkey or adds one. It goes inside an `AccountForm`. It renders nothing when
  passkeys are off.
- `Status` is the result of the last action, or null: `Status.Text` and `Status.IsError`.
- Addresses such as `RegisterUrl` or `ForgotPasswordUrl` are null when the app doesn't offer the thing. Leave the link out
  then.
- Fields are ordinary `InputText` and `InputCheckbox` components bound to `Input`.

Everything can be in components of the app, such as a text field, a card or a list of recovery codes.

## What every app must have

The build fails when an app on `Devity.Sdk` doesn't have

- **DEVITY009**: every page, at the address below, inheriting the class below, with
  `@attribute [ExcludeFromInteractiveRouting]`;
- **DEVITY010**: every part of each page, somewhere in its markup or in the app's components that it uses. For the pages
  with fields, that includes a field for every property of the form's model, also the ones the app added.

It checks that a part is used, not how it looks or whether it can be seen.

| Address | Class | Parts | Only with |
| --- | --- | --- | --- |
| `/Account/AccessDenied` | `AccessDeniedPage` | |  |
| `/Account/ConfirmEmail` | `ConfirmEmailPage<TUser>` | `ResendConfirmationUrl`, `Status` | e-mail |
| `/Account/ConfirmEmailChange` | `ConfirmEmailChangePage<TUser>` | `Status` | e-mail |
| `/Account/ExternalLogin` | `ExternalLoginPage<TUser, TInput>` | `Input.*` (registration), `ProviderName` (registration), `RegisterForm` (registration), `Status` | external logins |
| `/Account/ForgotPassword` | `ForgotPasswordPage<TUser>` | `Input.*`, `SendForm`, `Status` | e-mail |
| `/Account/ForgotPasswordConfirmation` | `ForgotPasswordConfirmationPage` | | e-mail |
| `/Account/InvalidPasswordReset` | `InvalidPasswordResetPage` | | e-mail |
| `/Account/InvalidUser` | `InvalidUserPage` | `Status` | |
| `/Account/Lockout` | `LockoutPage` | |  |
| `/Account/Login` | `LoginPage<TUser>` | `ExternalLogins` (external logins), `ForgotPasswordUrl` (e-mail), `Input.*`, `LogInForm`, `Passkey` (passkeys), `RegisterUrl` (registration), `ResendConfirmationUrl` (e-mail), `Status` | |
| `/Account/LoginWith2fa` | `LoginWith2faPage<TUser>` | `Input.*`, `LogInForm`, `RecoveryCodeUrl`, `Status` | |
| `/Account/LoginWithRecoveryCode` | `LoginWithRecoveryCodePage<TUser>` | `Input.*`, `LogInForm`, `Status` | |
| `/Account/Register` | `RegisterPage<TUser, TInput>` | `ExternalLogins` (external logins), `Input.*` (registration), `LogInUrl`, `PasswordLength`, `RegisterForm`, `Status` | registration |
| `/Account/RegisterConfirmation` | `RegisterConfirmationPage<TUser>` | `DevelopmentLink`, `ResendConfirmationUrl`, `Status` | e-mail |
| `/Account/ResendEmailConfirmation` | `ResendEmailConfirmationPage<TUser>` | `Input.*`, `SendForm`, `Status` | e-mail |
| `/Account/ResetPassword` | `ResetPasswordPage<TUser>` | `Input.*`, `PasswordLength`, `ResetForm`, `Status` | e-mail |
| `/Account/ResetPasswordConfirmation` | `ResetPasswordConfirmationPage` | | e-mail |
| `/Account/Manage` | `ProfilePage<TUser>` | `Input.*`, `SaveForm`, `Status`, `UserName` | |
| `/Account/Manage/ChangePassword` | `ChangePasswordPage<TUser>` | `ChangeForm`, `Input.*`, `PasswordLength`, `Status` | |
| `/Account/Manage/DeletePersonalData` | `DeletePersonalDataPage<TUser>` | `DeleteForm`, `Input.*`, `NeedsPassword`, `Status` | |
| `/Account/Manage/Disable2fa` | `Disable2faPage<TUser>` | `Status`, `TurnOffForm` | |
| `/Account/Manage/Email` | `EmailPage<TUser>` | `ChangeForm` (e-mail), `Email`, `Input.*` (e-mail), `IsConfirmed`, `SendVerificationForm` (e-mail), `Status` | |
| `/Account/Manage/EnableAuthenticator` | `EnableAuthenticatorPage<TUser>` | `Input.*`, `Key`, `QrCode`, `RecoveryCodes`, `Status`, `VerifyForm` | |
| `/Account/Manage/ExternalLogins` | `ExternalLoginsPage<TUser>` | `Logins`, `Others`, `Status` | external logins |
| `/Account/Manage/GenerateRecoveryCodes` | `GenerateRecoveryCodesPage<TUser>` | `GenerateForm`, `RecoveryCodes`, `Status` | |
| `/Account/Manage/Passkeys` | `PasskeysPage<TUser>` | `AddForm`, `AddPasskey`, `Passkeys`, `Status` | passkeys |
| `/Account/Manage/PersonalData` | `PersonalDataPage<TUser>` | `DeleteUrl`, `DownloadForm`, `Status` | |
| `/Account/Manage/RenamePasskey/{Id}` | `RenamePasskeyPage<TUser>` | `Input.*`, `RenameForm`, `Status` | passkeys |
| `/Account/Manage/ResetAuthenticator` | `ResetAuthenticatorPage<TUser>` | `ResetForm`, `Status` | |
| `/Account/Manage/SetPassword` | `SetPasswordPage<TUser>` | `Input.*`, `PasswordLength`, `SetForm`, `Status` | external logins |
| `/Account/Manage/TwoFactorAuthentication` | `TwoFactorAuthenticationPage<TUser>` | `CanTrack`, `ForgetBrowserForm`, `IsEnabled`, `NewRecoveryCodesUrl`, `RecoveryCodesLeft`, `ResetUrl`, `SetUpUrl`, `Status`, `TurnOffUrl` | |

A new page or part in a later version of the package fails the build of the apps that don't have it, so an automatic
update waits for somebody to add it.

**Going without a feature.** An app without passkeys, external logins, registration or e-mail says so once, and its pages
and parts aren't required:

```csharp
[assembly: WithoutAccountFeature(AccountFeature.Passkeys, "Identity schema version 2 has no table for them")]
```

The app doesn't start when that feature is on after all.

**Going without one page or part.** `[SuppressMessage]` with a reason on the page:
`@attribute [System.Diagnostics.CodeAnalysis.SuppressMessage("Devity", "DEVITY010", Justification = "…")]`.

## Registration

- `o.RegistrationOpen = false` closes it, also for external logins.
- To ask for more, inherit `RegisterInput` and name the type on both pages that make accounts:
  `@inherits RegisterPage<ApplicationUser, MyInput>` and `@inherits ExternalLoginPage<ApplicationUser, MyInput>`. The
  build then fails until both have the new fields.
- `AccountEvents<TUser>` runs the app's code: `RefuseAsync` (an allow-list), `CreatingAsync` (copy the fields to the
  user), `CreatedAsync` (make a profile, store consents). Register it with
  `AddScoped<AccountEvents<ApplicationUser>, MyAccountEvents>()`.

## Texts

The pages' own texts are the app's. The messages from the package (`Status`, validation, Identity's errors and the
e-mails) are in English and Slovak and follow the request's UI culture; `o.Culture = "sk"` fixes one language.
`o.Texts["The passkey was saved."] = "..."` replaces a single message.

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

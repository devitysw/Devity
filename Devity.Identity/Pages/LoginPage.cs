using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Devity.Identity.Pages;

/// <summary>Logging in with a password, a passkey or an external login.</summary>
[AccountPage("/Account/Login", Skip = ["Input.Passkey"])]
public abstract class LoginPage<TUser> : AccountPageBase<TUser>
    where TUser : class
{
    [Inject] private ILogger<LoginPage<TUser>> Logger { get; set; } = default!;

    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected LoginInput Input { get; set; } = default!;
    [SupplyParameterFromQuery] protected string? ReturnUrl { get; set; }

    [AccountPart] protected AccountFormInfo LogInForm => Form("login", LogInAsync, Input,
        needsValidation: () => !UsesPasskey && string.IsNullOrEmpty(Input.Passkey?.Error));

    /// <summary>Goes in <see cref="LogInForm"/>. Null when passkeys are off.</summary>
    [AccountPart(Feature = AccountFeature.Passkeys)]
    protected PasskeyPrompt? Passkey => Options.UsePasskeys ? new() { Name = "Input.Passkey", EmailName = "Input.Email" } : null;

    /// <summary>Null when the app can't send e-mail.</summary>
    [AccountPart(Feature = AccountFeature.Email)]
    protected string? ForgotPasswordUrl => Mail.Available ? "Account/ForgotPassword" : null;

    /// <summary>Null when registration is closed.</summary>
    [AccountPart(Feature = AccountFeature.Registration)]
    protected string? RegisterUrl => Options.RegistrationOpen ? WithReturnUrl("Account/Register", ReturnUrl) : null;

    /// <summary>Null when accounts don't have to be confirmed, or the app can't send e-mail.</summary>
    [AccountPart(Feature = AccountFeature.Email)]
    protected string? ResendConfirmationUrl =>
        Mail.Available && (Users.Options.SignIn.RequireConfirmedAccount || Users.Options.SignIn.RequireConfirmedEmail)
            ? "Account/ResendEmailConfirmation" : null;

    /// <summary>Empty when the app has none.</summary>
    [AccountPart(Feature = AccountFeature.ExternalLogins)]
    protected IReadOnlyList<ExternalLoginOption> ExternalLogins { get; private set; } = [];

    private bool UsesPasskey => Options.UsePasskeys && !string.IsNullOrEmpty(Input.Passkey?.CredentialJson);

    protected override async Task OnInitializedAsync()
    {
        Input ??= new();
        ExternalLogins = await ExternalLoginsAsync(ReturnUrl);

        // A half-finished external login must not leak into this one.
        if (IsGet)
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
    }

    protected async Task LogInAsync()
    {
        if (!string.IsNullOrEmpty(Input.Passkey?.Error))
        {
            Error = T(Input.Passkey.Error);
            return;
        }

        var result = UsesPasskey
            ? await SignIn.PasskeySignInAsync(Input.Passkey!.CredentialJson!)
            : await SignIn.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, Options.LockoutOnFailure);

        if (result.Succeeded)
            Redirects.To(ReturnUrl);
        else if (result.RequiresTwoFactor)
            Redirects.To("Account/LoginWith2fa", new() { ["returnUrl"] = ReturnUrl, ["rememberMe"] = Input.RememberMe });
        else if (result.IsLockedOut)
        {
            Logger.LogWarning("A login was refused because the account is locked.");
            Redirects.To("Account/Lockout");
        }
        else
            Error = T("Invalid login attempt.");
    }

    public class LoginInput
    {
        [Required, EmailAddress, Display(Name = "Email")]
        public string Email { get; set; } = "";

        [Required, DataType(DataType.Password), Display(Name = "Password")]
        public string Password { get; set; } = "";

        public bool RememberMe { get; set; }

        public PasskeyInput? Passkey { get; set; }
    }
}

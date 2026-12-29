using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;

namespace Devity.Identity.Pages;

/// <summary>The second step of logging in: a code from an authenticator app.</summary>
[AccountPage("/Account/LoginWith2fa")]
public abstract class LoginWith2faPage<TUser> : TwoFactorPageBase<TUser>
    where TUser : class
{
    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected TwoFactorInput Input { get; set; } = default!;
    [SupplyParameterFromQuery] protected bool RememberMe { get; set; }

    [AccountPart] protected AccountFormInfo LogInForm => Form("login-with-2fa", LogInAsync, Input);

    /// <summary>Logging in with a recovery code instead.</summary>
    [AccountPart] protected string RecoveryCodeUrl => WithReturnUrl("Account/LoginWithRecoveryCode", ReturnUrl);

    protected override Task OnInitializedAsync()
    {
        Input ??= new();
        return base.OnInitializedAsync();
    }

    protected async Task LogInAsync()
    {
        var code = Input.TwoFactorCode!.Replace(" ", "").Replace("-", "");
        if (!Finish(await SignIn.TwoFactorAuthenticatorSignInAsync(code, RememberMe, Input.RememberMachine)))
            Error = T("Invalid authenticator code.");
    }

    public class TwoFactorInput
    {
        [Required, StringLength(7, MinimumLength = 6, ErrorMessage = "The {0} must be {2} to {1} characters long."), Display(Name = "Authenticator code")]
        public string? TwoFactorCode { get; set; }

        public bool RememberMachine { get; set; }
    }
}

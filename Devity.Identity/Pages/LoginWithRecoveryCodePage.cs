using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;

namespace Devity.Identity.Pages;

/// <summary>The second step of logging in: a recovery code, which works once.</summary>
[AccountPage("/Account/LoginWithRecoveryCode")]
public abstract class LoginWithRecoveryCodePage<TUser> : TwoFactorPageBase<TUser>
    where TUser : class
{
    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected RecoveryCodeInput Input { get; set; } = default!;

    [AccountPart] protected AccountFormInfo LogInForm => Form("login-with-recovery-code", LogInAsync, Input);

    protected override Task OnInitializedAsync()
    {
        Input ??= new();
        return base.OnInitializedAsync();
    }

    protected async Task LogInAsync()
    {
        if (!Finish(await SignIn.TwoFactorRecoveryCodeSignInAsync(Input.RecoveryCode.Replace(" ", ""))))
            Error = T("Invalid recovery code.");
    }

    public class RecoveryCodeInput
    {
        [Required, Display(Name = "Recovery code")]
        public string RecoveryCode { get; set; } = "";
    }
}

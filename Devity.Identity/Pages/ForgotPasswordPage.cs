using Microsoft.AspNetCore.Components;

namespace Devity.Identity.Pages;

/// <summary>Asks for a link to choose a new password.</summary>
[AccountPage("/Account/ForgotPassword", Feature = AccountFeature.Email)]
public abstract class ForgotPasswordPage<TUser> : AccountPageBase<TUser>
    where TUser : class
{
    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected EmailInput Input { get; set; } = default!;

    /// <summary>Null when the app can't send e-mail; the status says so.</summary>
    [AccountPart] protected AccountFormInfo? SendForm => Mail.Available ? Form("forgot-password", SendLinkAsync, Input) : null;

    protected override void OnInitialized()
    {
        Input ??= new();
        if (!Mail.Available)
            Error = T("This app can't send emails, so you can't reset your password here.");
    }

    protected async Task SendLinkAsync()
    {
        // The next page is the same for every address, so nobody can find out who has an account.
        if (await Users.FindByEmailAsync(Input.Email) is { } user && await Users.IsEmailConfirmedAsync(user))
        {
            var code = AccountLinks.Encode(await Users.GeneratePasswordResetTokenAsync(user));
            await Mail.SendPasswordResetAsync(user, Input.Email, Links.Build("Account/ResetPassword", new() { ["code"] = code }));
        }

        Redirects.To("Account/ForgotPasswordConfirmation");
    }
}

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace Devity.Identity.Pages;

/// <summary>A new key for the authenticator app; the old one stops working.</summary>
[AccountPage("/Account/Manage/ResetAuthenticator")]
public abstract class ResetAuthenticatorPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    [Inject] private ILogger<ResetAuthenticatorPage<TUser>> Logger { get; set; } = default!;

    [AccountPart] protected AccountFormInfo ResetForm => Form("reset-authenticator", ResetAsync);

    protected async Task ResetAsync()
    {
        if (CurrentUser is null)
            return;

        await Users.SetTwoFactorEnabledAsync(CurrentUser, false);
        await Users.ResetAuthenticatorKeyAsync(CurrentUser);
        await SignIn.RefreshSignInAsync(CurrentUser);
        Logger.LogInformation("User {UserId} reset their authenticator app.", await Users.GetUserIdAsync(CurrentUser));
        Redirects.ToWithStatus("Account/Manage/EnableAuthenticator", T("The key was reset. Set up your authenticator app with the new one."), HttpContext);
    }
}

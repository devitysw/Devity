using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace Devity.Identity.Pages;

/// <summary>Turning off two-factor authentication.</summary>
[AccountPage("/Account/Manage/Disable2fa")]
public abstract class Disable2faPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    [Inject] private ILogger<Disable2faPage<TUser>> Logger { get; set; } = default!;

    [AccountPart] protected AccountFormInfo TurnOffForm => Form("disable-2fa", DisableAsync);

    protected override async Task LoadAsync(TUser user)
    {
        if (IsGet && !await Users.GetTwoFactorEnabledAsync(user))
            Redirects.To("Account/Manage/TwoFactorAuthentication");
    }

    protected async Task DisableAsync()
    {
        if (CurrentUser is null)
            return;

        var result = await Users.SetTwoFactorEnabledAsync(CurrentUser, false);
        if (!result.Succeeded)
        {
            Error = Describe(result);
            return;
        }

        await SignIn.RefreshSignInAsync(CurrentUser);
        Logger.LogInformation("User {UserId} turned off two-factor authentication.", await Users.GetUserIdAsync(CurrentUser));
        Redirects.ToWithStatus("Account/Manage/TwoFactorAuthentication", T("Two-factor authentication is off."), HttpContext);
    }
}

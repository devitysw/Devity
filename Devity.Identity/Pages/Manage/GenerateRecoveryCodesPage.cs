using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace Devity.Identity.Pages;

/// <summary>New recovery codes; the old ones stop working.</summary>
[AccountPage("/Account/Manage/GenerateRecoveryCodes")]
public abstract class GenerateRecoveryCodesPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    [Inject] private ILogger<GenerateRecoveryCodesPage<TUser>> Logger { get; set; } = default!;

    /// <summary>The new codes, shown only this once instead of the form; null before.</summary>
    [AccountPart] protected IReadOnlyList<string>? RecoveryCodes { get; private set; }

    [AccountPart] protected AccountFormInfo GenerateForm => Form("generate-recovery-codes", GenerateAsync);

    protected override async Task LoadAsync(TUser user)
    {
        if (!await Users.GetTwoFactorEnabledAsync(user))
            Redirects.To("Account/Manage/TwoFactorAuthentication");
    }

    protected async Task GenerateAsync()
    {
        if (CurrentUser is null || !await Users.GetTwoFactorEnabledAsync(CurrentUser))
            return;

        RecoveryCodes = [.. await Users.GenerateNewTwoFactorRecoveryCodesAsync(CurrentUser, 10) ?? []];
        await SignIn.RefreshSignInAsync(CurrentUser);
        Logger.LogInformation("User {UserId} generated new recovery codes.", await Users.GetUserIdAsync(CurrentUser));
        Message = T("You have new recovery codes.");
    }
}

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;

namespace Devity.Identity.Pages;

/// <summary>A first password for an account made with an external login.</summary>
[AccountPage("/Account/Manage/SetPassword", Feature = AccountFeature.ExternalLogins)]
public abstract class SetPasswordPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected NewPasswordInput Input { get; set; } = default!;

    [AccountPart] protected AccountFormInfo SetForm => Form("set-password", SetAsync, Input);

    /// <summary>The shortest password that is accepted, to say before somebody tries a shorter one.</summary>
    [AccountPart] protected int PasswordLength => Users.Options.Password.RequiredLength;

    protected override void CreateInput() => Input ??= new();

    protected override async Task LoadAsync(TUser user)
    {
        if (await Users.HasPasswordAsync(user))
            Redirects.To("Account/Manage/ChangePassword");
    }

    protected async Task SetAsync()
    {
        if (CurrentUser is null)
            return;

        var result = await Users.AddPasswordAsync(CurrentUser, Input.NewPassword);
        if (!result.Succeeded)
        {
            Error = Describe(result);
            return;
        }

        await SignIn.RefreshSignInAsync(CurrentUser);
        Redirects.ToWithStatus("Account/Manage/ChangePassword", T("Your password has been set."), HttpContext);
    }
}

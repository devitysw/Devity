using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace Devity.Identity.Pages;

/// <summary>Changing the password.</summary>
[AccountPage("/Account/Manage/ChangePassword")]
public abstract class ChangePasswordPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    [Inject] private ILogger<ChangePasswordPage<TUser>> Logger { get; set; } = default!;

    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected ChangePasswordInput Input { get; set; } = default!;

    [AccountPart] protected AccountFormInfo ChangeForm => Form("change-password", ChangeAsync, Input);

    /// <summary>The shortest password that is accepted, to say before somebody tries a shorter one.</summary>
    [AccountPart] protected int PasswordLength => Users.Options.Password.RequiredLength;

    protected override void CreateInput() => Input ??= new();

    protected override async Task LoadAsync(TUser user)
    {
        if (!await Users.HasPasswordAsync(user))
            Redirects.To("Account/Manage/SetPassword");
    }

    protected async Task ChangeAsync()
    {
        if (CurrentUser is null)
            return;

        var result = await Users.ChangePasswordAsync(CurrentUser, Input.OldPassword, Input.NewPassword);
        if (!result.Succeeded)
        {
            Error = Describe(result);
            return;
        }

        await SignIn.RefreshSignInAsync(CurrentUser);
        Logger.LogInformation("User {UserId} changed their password.", await Users.GetUserIdAsync(CurrentUser));
        Redirects.ToCurrentPageWithStatus(T("Your password has been changed."), HttpContext);
    }

    public class ChangePasswordInput : NewPasswordInput
    {
        [Required, DataType(DataType.Password), Display(Name = "Current password")]
        public string OldPassword { get; set; } = "";
    }
}

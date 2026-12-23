using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace Devity.Identity.Pages;

/// <summary>Deleting the account.</summary>
[AccountPage("/Account/Manage/DeletePersonalData")]
public abstract class DeletePersonalDataPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    [Inject] private ILogger<DeletePersonalDataPage<TUser>> Logger { get; set; } = default!;

    /// <summary>Whether to ask for the password; an account can be without one.</summary>
    [AccountPart] protected bool NeedsPassword { get; private set; }

    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected DeleteInput Input { get; set; } = default!;

    [AccountPart] protected AccountFormInfo DeleteForm => Form("delete-user", DeleteAsync, Input);

    protected override void CreateInput() => Input ??= new();

    protected override async Task LoadAsync(TUser user) => NeedsPassword = await Users.HasPasswordAsync(user);

    protected async Task DeleteAsync()
    {
        if (CurrentUser is null)
            return;

        if (NeedsPassword && !await Users.CheckPasswordAsync(CurrentUser, Input.Password))
        {
            Error = T("Incorrect password.");
            return;
        }

        var id = await Users.GetUserIdAsync(CurrentUser);
        var result = await Users.DeleteAsync(CurrentUser);
        if (!result.Succeeded)
        {
            Error = Describe(result);
            return;
        }

        await SignIn.SignOutAsync();
        Logger.LogInformation("User {UserId} deleted their account.", id);
        Redirects.To("");
    }

    public class DeleteInput
    {
        [DataType(DataType.Password), Display(Name = "Password")]
        public string Password { get; set; } = "";
    }
}

using Microsoft.AspNetCore.Components;

namespace Devity.Identity.Pages;

/// <summary>The link in the e-mail that confirms a new address.</summary>
[AccountPage("/Account/ConfirmEmailChange", Feature = AccountFeature.Email)]
public abstract class ConfirmEmailChangePage<TUser> : AccountPageBase<TUser>
    where TUser : class
{
    [SupplyParameterFromQuery] protected string? UserId { get; set; }
    [SupplyParameterFromQuery] protected string? Email { get; set; }
    [SupplyParameterFromQuery] protected string? Code { get; set; }

    protected override async Task OnInitializedAsync()
    {
        var user = UserId is null ? null : await Users.FindByIdAsync(UserId);
        var token = AccountLinks.Decode(Code);
        if (user is null || token is null || string.IsNullOrEmpty(Email))
        {
            Error = T("This confirmation link is not valid or has expired.");
            return;
        }

        // People log in with their e-mail address, so the user name follows it, unless the app names users otherwise.
        var renames = string.Equals(await Users.GetUserNameAsync(user), await Users.GetEmailAsync(user), StringComparison.OrdinalIgnoreCase);

        var result = await Users.ChangeEmailAsync(user, Email, token);
        if (!result.Succeeded)
        {
            Error = T("This confirmation link is not valid or has expired.");
            return;
        }

        if (renames && !(result = await Users.SetUserNameAsync(user, Email)).Succeeded)
        {
            Error = Describe(result);
            return;
        }

        if (Users.GetUserId(HttpContext.User) == await Users.GetUserIdAsync(user))
            await SignIn.RefreshSignInAsync(user);

        Message = T("Your email address has been changed.");
    }
}

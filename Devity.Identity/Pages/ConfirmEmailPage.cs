using Microsoft.AspNetCore.Components;

namespace Devity.Identity.Pages;

/// <summary>The link in the e-mail that confirms an account; only shown when the link is wrong.</summary>
[AccountPage("/Account/ConfirmEmail", Feature = AccountFeature.Email)]
public abstract class ConfirmEmailPage<TUser> : AccountPageBase<TUser>
    where TUser : class
{
    /// <summary>Null when the app can't send e-mail.</summary>
    [AccountPart] protected string? ResendConfirmationUrl => Mail.Available ? "Account/ResendEmailConfirmation" : null;

    [SupplyParameterFromQuery] protected string? UserId { get; set; }
    [SupplyParameterFromQuery] protected string? Code { get; set; }
    [SupplyParameterFromQuery] protected string? ReturnUrl { get; set; }

    protected override async Task OnInitializedAsync()
    {
        if (UserId is null || Code is null)
        {
            Redirects.To("");
            return;
        }

        var user = await Users.FindByIdAsync(UserId);
        var token = AccountLinks.Decode(Code);
        if (user is null || token is null || !(await Users.ConfirmEmailAsync(user, token)).Succeeded)
        {
            Error = T("This confirmation link is not valid or has expired.");
            return;
        }

        var next = HttpContext.User.Identity?.IsAuthenticated == true
            ? "Account/Manage/Email"
            : WithReturnUrl("Account/Login", ReturnUrl);
        Redirects.ToWithStatus(next, T("Thank you for confirming your email."), HttpContext);
    }
}

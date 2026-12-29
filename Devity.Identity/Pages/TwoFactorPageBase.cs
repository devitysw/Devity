using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;

namespace Devity.Identity.Pages;

/// <summary>The second step of logging in: only reachable after the password.</summary>
public abstract class TwoFactorPageBase<TUser> : AccountPageBase<TUser>
    where TUser : class
{
    [SupplyParameterFromQuery] protected string? ReturnUrl { get; set; }

    protected override async Task OnInitializedAsync()
    {
        if (await SignIn.GetTwoFactorAuthenticationUserAsync() is null)
            Redirects.To(WithReturnUrl("Account/Login", ReturnUrl));
    }

    /// <summary>Goes on after a code was checked; false when the code was wrong.</summary>
    protected bool Finish(SignInResult result)
    {
        if (result.Succeeded)
            Redirects.To(ReturnUrl);
        else if (result.IsLockedOut)
            Redirects.To("Account/Lockout");
        else
            return false;

        return true;
    }
}

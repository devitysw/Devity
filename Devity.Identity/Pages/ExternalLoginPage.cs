using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;

namespace Devity.Identity.Pages;

/// <summary>Where an external login comes back to; somebody new finishes making the account here.</summary>
[AccountPage("/Account/ExternalLogin", Feature = AccountFeature.ExternalLogins, Skip = ["Input.Password", "Input.ConfirmPassword"])]
public abstract class ExternalLoginPage<TUser, TInput> : NewAccountPageBase<TUser, TInput>
    where TUser : class
    where TInput : RegisterInput, new()
{
    protected ExternalLoginInfo? Login { get; private set; }

    /// <summary>Who the person is signed in with.</summary>
    [AccountPart(Feature = AccountFeature.Registration)]
    protected string? ProviderName => Login?.ProviderDisplayName ?? Login?.LoginProvider;

    /// <summary>Null while the page leads somewhere else.</summary>
    [AccountPart(Feature = AccountFeature.Registration)]
    protected AccountFormInfo? RegisterForm => Login is null ? null
        : Form("confirmation", () => CreateAsync(Login), Input, skip: [nameof(RegisterInput.Password), nameof(RegisterInput.ConfirmPassword)]);

    [SupplyParameterFromQuery] protected string? RemoteError { get; set; }

    protected override async Task OnInitializedAsync()
    {
        Input ??= new();

        var login = RemoteError is null ? await SignIn.GetExternalLoginInfoAsync() : null;
        if (login is null)
        {
            Redirects.ToWithStatus("Account/Login", T("The external login did not work. Please try again."), HttpContext, isError: true);
            return;
        }

        if (!IsGet)
        {
            Login = login;
            return;
        }

        var result = await SignIn.ExternalLoginSignInAsync(login.LoginProvider, login.ProviderKey, isPersistent: false, bypassTwoFactor: true);
        if (result.Succeeded)
            Redirects.To(ReturnUrl);
        else if (result.IsLockedOut)
            Redirects.To("Account/Lockout");
        else if (result.IsNotAllowed)
            Redirects.ToWithStatus("Account/Login", T("Please confirm your email address first."), HttpContext, isError: true);
        else if (!Options.RegistrationOpen)
            Redirects.ToWithStatus("Account/Login", T("Registration is closed."), HttpContext, isError: true);
        else
        {
            Login = login;
            Input.Email = login.Principal.FindFirstValue(ClaimTypes.Email) ?? "";
        }
    }
}

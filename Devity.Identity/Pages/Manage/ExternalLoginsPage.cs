using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;

namespace Devity.Identity.Pages;

/// <summary>The external logins of the account, and adding others.</summary>
[AccountPage("/Account/Manage/ExternalLogins", Feature = AccountFeature.ExternalLogins)]
public abstract class ExternalLoginsPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    // Whether there is still a way to log in after one is removed.
    private bool _canRemove;

    [AccountPart] protected IReadOnlyList<LinkedLogin> Logins { get; private set; } = [];

    /// <summary>Those that can be added.</summary>
    [AccountPart] protected IReadOnlyList<ExternalLoginOption> Others { get; private set; } = [];

    [SupplyParameterFromForm] protected string? LoginProvider { get; set; }
    [SupplyParameterFromForm] protected string? ProviderKey { get; set; }
    [SupplyParameterFromQuery] protected string? Action { get; set; }

    protected override async Task LoadAsync(TUser user)
    {
        var logins = await Users.GetLoginsAsync(user);
        _canRemove = logins.Count > 1 || await Users.HasPasswordAsync(user);

        Logins = [.. logins.Select(login => new LinkedLogin
        {
            Scheme = login.LoginProvider,
            Name = login.ProviderDisplayName ?? login.LoginProvider,
            RemoveForm = _canRemove
                ? Form($"remove-login-{login.LoginProvider}", RemoveAsync, hidden: new()
                {
                    [nameof(LoginProvider)] = login.LoginProvider, [nameof(ProviderKey)] = login.ProviderKey,
                })
                : null,
        })];
        Others = [.. (await SignIn.GetExternalAuthenticationSchemesAsync())
            .Where(scheme => logins.All(login => login.LoginProvider != scheme.Name))
            .Select(scheme => new ExternalLoginOption
            {
                Scheme = scheme.Name,
                Name = scheme.DisplayName ?? scheme.Name,
                Form = AccountFormInfo.PostTo("Account/Manage/LinkExternalLogin", new() { ["provider"] = scheme.Name }),
            })];

        if (IsGet && Action == DevityIdentityEndpoints.LinkLoginCallback)
            await LinkAsync(user);
    }

    private async Task LinkAsync(TUser user)
    {
        // The user's id guards against a login that somebody else started.
        var login = await SignIn.GetExternalLoginInfoAsync(await Users.GetUserIdAsync(user));
        if (login is null || !(await Users.AddLoginAsync(user, login)).Succeeded)
        {
            Redirects.ToCurrentPageWithStatus(T("The external login was not added. It may belong to another account."), HttpContext, isError: true);
            return;
        }

        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        await SignIn.RefreshSignInAsync(user);
        Redirects.ToCurrentPageWithStatus(T("The external login was added."), HttpContext);
    }

    protected async Task RemoveAsync()
    {
        if (CurrentUser is null)
            return;

        if (!_canRemove || LoginProvider is null || ProviderKey is null
            || !(await Users.RemoveLoginAsync(CurrentUser, LoginProvider, ProviderKey)).Succeeded)
        {
            Redirects.ToCurrentPageWithStatus(T("The external login was not removed."), HttpContext, isError: true);
            return;
        }

        await SignIn.RefreshSignInAsync(CurrentUser);
        Redirects.ToCurrentPageWithStatus(T("The external login was removed."), HttpContext);
    }
}

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Devity.Identity.Pages;

/// <summary>Making an account, with a password or with an external login.</summary>
public abstract class NewAccountPageBase<TUser, TInput> : AccountPageBase<TUser>
    where TUser : class
    where TInput : RegisterInput, new()
{
    [Inject] private IUserStore<TUser> Store { get; set; } = default!;
    [Inject] private AccountEvents<TUser> Events { get; set; } = default!;
    [Inject] private ILogger<NewAccountPageBase<TUser, TInput>> Logger { get; set; } = default!;

    [AccountPart(Fields = true, Feature = AccountFeature.Registration)]
    [SupplyParameterFromForm] protected TInput Input { get; set; } = default!;
    [SupplyParameterFromQuery] protected string? ReturnUrl { get; set; }

    protected async Task CreateAsync(ExternalLoginInfo? login)
    {
        if (!Options.RegistrationOpen)
        {
            Error = T("Registration is closed.");
            return;
        }

        // Not `new()`: the app's user class can have required members.
        var user = Activator.CreateInstance<TUser>();
        var account = new NewAccount<TUser>(user, Input, HttpContext, login);

        if (await Events.RefuseAsync(account) is { } reason)
        {
            Error = T(reason);
            return;
        }

        await Store.SetUserNameAsync(user, Input.Email, CancellationToken.None);
        await ((IUserEmailStore<TUser>)Store).SetEmailAsync(user, Input.Email, CancellationToken.None);
        await Events.CreatingAsync(account);

        var result = login is null ? await Users.CreateAsync(user, Input.Password) : await Users.CreateAsync(user);
        if (result.Succeeded && login is not null)
        {
            result = await Users.AddLoginAsync(user, login);

            // Without a password or a login nobody could ever sign in, and the address would stay taken.
            if (!result.Succeeded)
                await Users.DeleteAsync(user);
        }

        if (!result.Succeeded)
        {
            Error = Describe(result);
            return;
        }

        Logger.LogInformation("User {UserId} created an account.", await Users.GetUserIdAsync(user));
        await Events.CreatedAsync(account);

        var sent = !Mail.Available || await SendConfirmationAsync(user, Input.Email, ReturnUrl);

        if (Users.Options.SignIn.RequireConfirmedAccount || Users.Options.SignIn.RequireConfirmedEmail)
        {
            Redirects.To("Account/RegisterConfirmation", new()
            {
                ["email"] = Input.Email, ["returnUrl"] = ReturnUrl, ["emailSendFailed"] = sent ? null : true,
            });
            return;
        }

        await SignIn.SignInAsync(user, isPersistent: false, login?.LoginProvider);
        Redirects.To(ReturnUrl);
    }
}

using System.ComponentModel.DataAnnotations;

namespace Devity.Identity.Pages;

/// <summary>Making an account. <typeparamref name="TInput"/> can have the app's own fields; <see cref="AccountEvents{TUser}"/> saves them.</summary>
[AccountPage("/Account/Register", Feature = AccountFeature.Registration)]
public abstract class RegisterPage<TUser, TInput> : NewAccountPageBase<TUser, TInput>
    where TUser : class
    where TInput : RegisterInput, new()
{
    /// <summary>Null when registration is closed; the status says so.</summary>
    [AccountPart] protected AccountFormInfo? RegisterForm =>
        Options.RegistrationOpen ? Form("register", () => CreateAsync(login: null), Input) : null;

    /// <summary>For people who have an account.</summary>
    [AccountPart] protected string LogInUrl => WithReturnUrl("Account/Login", ReturnUrl);

    /// <summary>The shortest password that is accepted, to say before somebody tries a shorter one.</summary>
    [AccountPart] protected int PasswordLength => Users.Options.Password.RequiredLength;

    /// <summary>Empty when the app has none, or registration is closed.</summary>
    [AccountPart(Feature = AccountFeature.ExternalLogins)]
    protected IReadOnlyList<ExternalLoginOption> ExternalLogins { get; private set; } = [];

    protected override async Task OnInitializedAsync()
    {
        Input ??= new();

        if (Options.RegistrationOpen)
            ExternalLogins = await ExternalLoginsAsync(ReturnUrl);
        else
            Error = T("Registration is closed.");
    }
}

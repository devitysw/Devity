using Microsoft.AspNetCore.Components;

namespace Devity.Identity.Pages;

/// <summary>Asks for the confirmation e-mail again.</summary>
[AccountPage("/Account/ResendEmailConfirmation", Feature = AccountFeature.Email)]
public abstract class ResendEmailConfirmationPage<TUser> : AccountPageBase<TUser>
    where TUser : class
{
    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected EmailInput Input { get; set; } = default!;

    /// <summary>Null when the app can't send e-mail; the status says so.</summary>
    [AccountPart] protected AccountFormInfo? SendForm => Mail.Available ? Form("resend-email-confirmation", ResendAsync, Input) : null;

    protected override void OnInitialized()
    {
        Input ??= new();
        if (!Mail.Available)
            Error = T("This app can't send emails.");
    }

    protected async Task ResendAsync()
    {
        if (await Users.FindByEmailAsync(Input.Email) is { } user && !await Users.IsEmailConfirmedAsync(user))
            await SendConfirmationAsync(user, Input.Email);

        // The same answer for every address, so nobody can find out who has an account.
        Message = T("If this address is waiting for confirmation, we have sent an email to it.");
    }
}

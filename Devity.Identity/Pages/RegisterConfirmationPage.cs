using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Hosting;

namespace Devity.Identity.Pages;

/// <summary>After registration, when the account must be confirmed; the status says what to do.</summary>
[AccountPage("/Account/RegisterConfirmation", Feature = AccountFeature.Email)]
public abstract class RegisterConfirmationPage<TUser> : AccountPageBase<TUser>
    where TUser : class
{
    [Inject] private IHostEnvironment Environment { get; set; } = default!;

    /// <summary>Confirms the account in Development when no mail is set up; otherwise null.</summary>
    [AccountPart] protected string? DevelopmentLink { get; private set; }

    /// <summary>Null when the app can't send e-mail.</summary>
    [AccountPart] protected string? ResendConfirmationUrl => Mail.Available ? "Account/ResendEmailConfirmation" : null;

    [SupplyParameterFromQuery] protected string? Email { get; set; }
    [SupplyParameterFromQuery] protected string? ReturnUrl { get; set; }
    [SupplyParameterFromQuery] protected bool EmailSendFailed { get; set; }

    protected override async Task OnInitializedAsync()
    {
        if (string.IsNullOrEmpty(Email))
        {
            Redirects.To("");
            return;
        }

        // Never outside Development: whoever has the link can confirm an address that isn't theirs.
        if (!Mail.Available && Environment.IsDevelopment() && await Users.FindByEmailAsync(Email) is { } user)
            DevelopmentLink = await ConfirmationLinkAsync(user, ReturnUrl);

        if (EmailSendFailed)
            Error = T("Your account was created, but the confirmation email could not be sent. Please ask for a new one.");
        else if (DevelopmentLink is null)
            Message = T("We have sent you an email. Open the link in it to confirm your account.");
    }
}

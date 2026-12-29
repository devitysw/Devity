using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;

namespace Devity.Identity.Pages;

/// <summary>The address of the account.</summary>
[AccountPage("/Account/Manage/Email")]
public abstract class EmailPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    private const string SendFailed = "The email could not be sent. Please try again later.";

    [AccountPart] protected string? Email { get; private set; }
    [AccountPart] protected bool IsConfirmed { get; private set; }

    [AccountPart(Fields = true, Feature = AccountFeature.Email)]
    [SupplyParameterFromForm(FormName = "change-email")] protected ChangeEmailInput Input { get; set; } = default!;

    /// <summary>Null when the address is confirmed, or the app can't send e-mail.</summary>
    [AccountPart(Feature = AccountFeature.Email)]
    protected AccountFormInfo? SendVerificationForm => Mail.Available && !IsConfirmed ? Form("send-verification", SendVerificationAsync) : null;

    /// <summary>Null when the app can't send e-mail.</summary>
    [AccountPart(Feature = AccountFeature.Email)]
    protected AccountFormInfo? ChangeForm => Mail.Available ? Form("change-email", ChangeAsync, Input) : null;

    protected override void CreateInput() => Input ??= new();

    protected override async Task LoadAsync(TUser user)
    {
        Email = await Users.GetEmailAsync(user);
        IsConfirmed = await Users.IsEmailConfirmedAsync(user);
        Input.NewEmail ??= Email;
    }

    protected async Task ChangeAsync()
    {
        if (CurrentUser is null || Input.NewEmail is null)
            return;

        if (Input.NewEmail == Email)
        {
            Message = T("Your email is unchanged.");
            return;
        }

        var link = Links.Build("Account/ConfirmEmailChange", new()
        {
            ["userId"] = await Users.GetUserIdAsync(CurrentUser),
            ["email"] = Input.NewEmail,
            ["code"] = AccountLinks.Encode(await Users.GenerateChangeEmailTokenAsync(CurrentUser, Input.NewEmail)),
        });

        if (await Mail.SendEmailChangeAsync(CurrentUser, Input.NewEmail, link))
            Message = T("We have sent an email to your new address. Open the link in it to finish the change.");
        else
            Error = T(SendFailed);
    }

    protected async Task SendVerificationAsync()
    {
        if (CurrentUser is null || Email is null)
            return;

        if (await SendConfirmationAsync(CurrentUser, Email))
            Message = T("We have sent you an email. Open the link in it to confirm your address.");
        else
            Error = T(SendFailed);
    }

    public class ChangeEmailInput
    {
        [Required, EmailAddress, Display(Name = "New email")]
        public string? NewEmail { get; set; }
    }
}

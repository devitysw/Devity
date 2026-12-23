using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;

namespace Devity.Identity.Pages;

/// <summary>The link in the e-mail for a forgotten password: choosing a new one.</summary>
[AccountPage("/Account/ResetPassword", Feature = AccountFeature.Email, Skip = ["Input.Code"])]
public abstract class ResetPasswordPage<TUser> : AccountPageBase<TUser>
    where TUser : class
{
    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected ResetInput Input { get; set; } = default!;
    [SupplyParameterFromQuery] protected string? Code { get; set; }

    [AccountPart] protected AccountFormInfo ResetForm => Form("reset-password", ResetAsync, Input, hidden: new() { ["Input.Code"] = Input.Code });

    /// <summary>The shortest password that is accepted, to say before somebody tries a shorter one.</summary>
    [AccountPart] protected int PasswordLength => Users.Options.Password.RequiredLength;

    protected override void OnInitialized()
    {
        Input ??= new();

        if (AccountLinks.Decode(Code) is { } token)
            Input.Code = token;
        else
            Redirects.To("Account/InvalidPasswordReset");
    }

    protected async Task ResetAsync()
    {
        if (await Users.FindByEmailAsync(Input.Email) is { } user)
        {
            var result = await Users.ResetPasswordAsync(user, Input.Code, Input.Password);
            if (!result.Succeeded)
            {
                Error = Describe(result);
                return;
            }
        }

        Redirects.To("Account/ResetPasswordConfirmation");
    }

    public class ResetInput
    {
        [Required, EmailAddress, Display(Name = "Email")]
        public string Email { get; set; } = "";

        [Required, DataType(DataType.Password), Display(Name = "New password")]
        public string Password { get; set; } = "";

        [DataType(DataType.Password), Display(Name = "Confirm password")]
        [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
        public string ConfirmPassword { get; set; } = "";

        public string Code { get; set; } = "";
    }
}

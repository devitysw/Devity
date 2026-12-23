using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;

namespace Devity.Identity.Pages;

/// <summary>The first page of the account settings.</summary>
[AccountPage("/Account/Manage")]
public abstract class ProfilePage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    private string? _phoneNumber;

    [AccountPart] protected string? UserName { get; private set; }

    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected ProfileInput Input { get; set; } = default!;

    [AccountPart] protected AccountFormInfo SaveForm => Form("profile", SaveAsync, Input);

    protected override void CreateInput() => Input ??= new();

    protected override async Task LoadAsync(TUser user)
    {
        UserName = await Users.GetUserNameAsync(user);
        _phoneNumber = await Users.GetPhoneNumberAsync(user);

        // An empty field in a submitted form means that the number is to be removed.
        if (IsGet)
            Input.PhoneNumber = _phoneNumber;
    }

    protected async Task SaveAsync()
    {
        if (CurrentUser is null)
            return;

        if (Input.PhoneNumber != _phoneNumber)
        {
            var result = await Users.SetPhoneNumberAsync(CurrentUser, Input.PhoneNumber);
            if (!result.Succeeded)
            {
                Error = Describe(result);
                return;
            }
        }

        await SignIn.RefreshSignInAsync(CurrentUser);
        Redirects.ToCurrentPageWithStatus(T("Your profile has been updated."), HttpContext);
    }

    public class ProfileInput
    {
        [Phone, Display(Name = "Phone number")]
        // An empty field is no number, which [Phone] accepts, unlike an empty text.
        public string? PhoneNumber { get; set => field = string.IsNullOrWhiteSpace(value) ? null : value; }
    }
}

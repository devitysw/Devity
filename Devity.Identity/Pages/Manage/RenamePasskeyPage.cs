using System.Buffers.Text;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;

namespace Devity.Identity.Pages;

/// <summary>A name for a passkey; also right after it is added.</summary>
[AccountPage("/Account/Manage/RenamePasskey/{Id}", Feature = AccountFeature.Passkeys)]
public abstract class RenamePasskeyPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    private UserPasskeyInfo? _passkey;

    /// <summary>The passkey's id, from the address.</summary>
    [Parameter] public string? Id { get; set; }

    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected NameInput Input { get; set; } = default!;

    /// <summary>Null when passkeys are off, and the page isn't found.</summary>
    [AccountPart] protected AccountFormInfo? RenameForm => Options.UsePasskeys ? Form("rename-passkey", RenameAsync, Input) : null;

    protected override void CreateInput() => Input ??= new();

    protected override async Task LoadAsync(TUser user)
    {
        if (!Options.UsePasskeys)
        {
            Navigation.NotFound();
            return;
        }

        _passkey = (await Users.GetPasskeysAsync(user)).FirstOrDefault(passkey => Base64Url.EncodeToString(passkey.CredentialId) == Id);
        if (_passkey is null)
            Redirects.ToWithStatus("Account/Manage/Passkeys", T("The passkey was not found."), HttpContext, isError: true);
        else if (IsGet)
            Input.Name = _passkey.Name ?? "";
    }

    protected async Task RenameAsync()
    {
        if (CurrentUser is null || _passkey is null)
            return;

        _passkey.Name = Input.Name;
        var result = await Users.AddOrUpdatePasskeyAsync(CurrentUser, _passkey);
        if (result.Succeeded)
            Redirects.ToWithStatus("Account/Manage/Passkeys", T("The passkey was saved."), HttpContext);
        else
            Error = Describe(result);
    }

    public class NameInput
    {
        [Required, StringLength(200, ErrorMessage = "The {0} can have at most {1} characters."), Display(Name = "Passkey name")]
        public string Name { get; set; } = "";
    }
}

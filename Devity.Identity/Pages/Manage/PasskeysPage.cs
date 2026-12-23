using System.Buffers.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;

namespace Devity.Identity.Pages;

/// <summary>The passkeys of the account.</summary>
[AccountPage("/Account/Manage/Passkeys", Feature = AccountFeature.Passkeys)]
public abstract class PasskeysPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    private const string TooMany = "You can't have more passkeys. Delete one to add another.";

    private IList<UserPasskeyInfo> _passkeys = [];

    [AccountPart] protected IReadOnlyList<AccountPasskey> Passkeys { get; private set; } = [];

    /// <summary>Null when the account can't have more; the status says so.</summary>
    [AccountPart] protected AccountFormInfo? AddForm =>
        Options.UsePasskeys && _passkeys.Count < Options.MaxPasskeys ? Form("add-passkey", AddAsync) : null;

    /// <summary>Goes in <see cref="AddForm"/>.</summary>
    [AccountPart] protected PasskeyPrompt AddPasskey { get; } = new() { Name = "Input", IsCreate = true };

    [SupplyParameterFromForm] protected string? Action { get; set; }
    [SupplyParameterFromForm] protected string? CredentialId { get; set; }
    [SupplyParameterFromForm(FormName = "add-passkey")] protected PasskeyInput Input { get; set; } = default!;

    protected override void CreateInput() => Input ??= new();

    protected override async Task LoadAsync(TUser user)
    {
        if (!Options.UsePasskeys)
        {
            Navigation.NotFound();
            return;
        }

        _passkeys = await Users.GetPasskeysAsync(user);
        Passkeys = [.. _passkeys.Select(passkey =>
        {
            var id = Base64Url.EncodeToString(passkey.CredentialId);
            return new AccountPasskey
            {
                Name = passkey.Name,
                CreatedAt = passkey.CreatedAt,
                RenameUrl = $"Account/Manage/RenamePasskey/{id}",
                DeleteForm = Form($"update-passkey-{id}", UpdateAsync, hidden: new() { ["CredentialId"] = id, ["Action"] = "delete" }),
            };
        })];

        if (_passkeys.Count >= Options.MaxPasskeys && Status is null)
            Error = T(TooMany);
    }

    protected async Task AddAsync()
    {
        if (CurrentUser is null)
            return;

        if (string.IsNullOrEmpty(Input.CredentialJson))
        {
            Fail(string.IsNullOrEmpty(Input.Error) ? "The browser did not provide a passkey." : Input.Error);
            return;
        }

        var attestation = await SignIn.PerformPasskeyAttestationAsync(Input.CredentialJson);
        if (!attestation.Succeeded || !(await Users.AddOrUpdatePasskeyAsync(CurrentUser, attestation.Passkey)).Succeeded)
        {
            Fail("The passkey could not be added.");
            return;
        }

        // Straight on to its name: "Unnamed passkey" tells nobody which device it is.
        Redirects.To($"Account/Manage/RenamePasskey/{Base64Url.EncodeToString(attestation.Passkey.CredentialId)}");
    }

    protected async Task UpdateAsync()
    {
        if (CurrentUser is null)
            return;

        if (_passkeys.FirstOrDefault(passkey => Base64Url.EncodeToString(passkey.CredentialId) == CredentialId) is not { } passkey)
            Fail("The passkey was not found.");
        else if (Action == "rename") // The template's form, from an app's old copy during a deployment.
            Redirects.To($"Account/Manage/RenamePasskey/{CredentialId}");
        else if (Action == "delete")
        {
            if ((await Users.RemovePasskeyAsync(CurrentUser, passkey.CredentialId)).Succeeded)
                Redirects.ToCurrentPageWithStatus(T("The passkey was deleted."), HttpContext);
            else
                Fail("The passkey could not be deleted.");
        }
    }

    private void Fail(string error) => Redirects.ToCurrentPageWithStatus(T(error), HttpContext, isError: true);
}

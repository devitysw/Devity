using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using QRCoder;

namespace Devity.Identity.Pages;

/// <summary>Setting up an authenticator app.</summary>
[AccountPage("/Account/Manage/EnableAuthenticator")]
public abstract class EnableAuthenticatorPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    [Inject] private ILogger<EnableAuthenticatorPage<TUser>> Logger { get; set; } = default!;

    /// <summary>The key as a QR code: an SVG that scales to the size of its container.</summary>
    [AccountPart] protected MarkupString QrCode { get; private set; }
    /// <summary>The key in groups of four letters, for typing.</summary>
    [AccountPart] protected string Key { get; private set; } = "";
    /// <summary>The new codes, shown only this once instead of the form; null before.</summary>
    [AccountPart] protected IReadOnlyList<string>? RecoveryCodes { get; private set; }

    [AccountPart(Fields = true)]
    [SupplyParameterFromForm] protected CodeInput Input { get; set; } = default!;

    [AccountPart] protected AccountFormInfo VerifyForm => Form("send-code", VerifyAsync, Input);

    protected override void CreateInput() => Input ??= new();

    protected override async Task LoadAsync(TUser user)
    {
        var key = await Users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await Users.ResetAuthenticatorKeyAsync(user);
            // The key's reset changes the security stamp, which the cookie has to match.
            await SignIn.RefreshSignInAsync(user);
            key = await Users.GetAuthenticatorKeyAsync(user);
        }

        Key = string.Join(' ', key!.ToLowerInvariant().Chunk(4).Select(part => new string(part)));

        // Made here on the server, so the secret never goes to anybody else.
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(AuthenticatorUri(await Users.GetEmailAsync(user) ?? "", key!), QRCodeGenerator.ECCLevel.Q);
        QrCode = new(new SvgQRCode(data).GetGraphic(4, "#000000", "#FFFFFF", drawQuietZones: true, SvgQRCode.SizingMode.ViewBoxAttribute));
    }

    private string AuthenticatorUri(string email, string key)
    {
        var app = Uri.EscapeDataString(Options.AppName);
        return $"otpauth://totp/{app}:{Uri.EscapeDataString(email)}?secret={key}&issuer={app}&digits=6";
    }

    protected async Task VerifyAsync()
    {
        if (CurrentUser is null)
            return;

        var code = Input.Code.Replace(" ", "").Replace("-", "");
        if (!await Users.VerifyTwoFactorTokenAsync(CurrentUser, Users.Options.Tokens.AuthenticatorTokenProvider, code))
        {
            Error = T("The verification code is not valid.");
            return;
        }

        await Users.SetTwoFactorEnabledAsync(CurrentUser, true);
        Logger.LogInformation("User {UserId} turned on two-factor authentication.", await Users.GetUserIdAsync(CurrentUser));

        var needsCodes = await Users.CountRecoveryCodesAsync(CurrentUser) == 0;
        if (needsCodes)
            RecoveryCodes = [.. await Users.GenerateNewTwoFactorRecoveryCodesAsync(CurrentUser, 10) ?? []];

        await SignIn.RefreshSignInAsync(CurrentUser);

        Message = T("Your authenticator app is set up.");
        if (!needsCodes)
            Redirects.ToWithStatus("Account/Manage/TwoFactorAuthentication", Message, HttpContext);
    }

    public class CodeInput
    {
        [Required, StringLength(7, MinimumLength = 6, ErrorMessage = "The {0} must be {2} to {1} characters long."), Display(Name = "Verification code")]
        public string Code { get; set; } = "";
    }
}

using Microsoft.AspNetCore.Http.Features;

namespace Devity.Identity.Pages;

/// <summary>The state of two-factor authentication, and the way to its settings.</summary>
[AccountPage("/Account/Manage/TwoFactorAuthentication")]
public abstract class TwoFactorAuthenticationPage<TUser> : ManagePageBase<TUser>
    where TUser : class
{
    /// <summary>False until the visitor accepts cookies, which it needs.</summary>
    [AccountPart] protected bool CanTrack { get; private set; } = true;
    protected bool HasKey { get; private set; }
    [AccountPart] protected bool IsEnabled { get; private set; }
    protected bool IsDeviceRemembered { get; private set; }
    /// <summary>Warn when few are left: without them a lost phone means a lost account.</summary>
    [AccountPart] protected int RecoveryCodesLeft { get; private set; }

    [AccountPart] protected string SetUpUrl => "Account/Manage/EnableAuthenticator";

    /// <summary>Null when there is no key to reset.</summary>
    [AccountPart] protected string? ResetUrl => HasKey ? "Account/Manage/ResetAuthenticator" : null;

    /// <summary>Null while it is off.</summary>
    [AccountPart] protected string? NewRecoveryCodesUrl => IsEnabled ? "Account/Manage/GenerateRecoveryCodes" : null;

    /// <summary>Null while it is off.</summary>
    [AccountPart] protected string? TurnOffUrl => IsEnabled ? "Account/Manage/Disable2fa" : null;

    /// <summary>Null unless this browser is remembered, so logging in here doesn't ask for a code.</summary>
    [AccountPart] protected AccountFormInfo? ForgetBrowserForm =>
        IsEnabled && IsDeviceRemembered ? Form("forget-browser", ForgetBrowserAsync) : null;

    protected override async Task LoadAsync(TUser user)
    {
        CanTrack = HttpContext.Features.Get<ITrackingConsentFeature>()?.CanTrack ?? true;
        HasKey = await Users.GetAuthenticatorKeyAsync(user) is not null;
        IsEnabled = await Users.GetTwoFactorEnabledAsync(user);
        IsDeviceRemembered = await SignIn.IsTwoFactorClientRememberedAsync(user);
        RecoveryCodesLeft = await Users.CountRecoveryCodesAsync(user);
    }

    protected async Task ForgetBrowserAsync()
    {
        await SignIn.ForgetTwoFactorClientAsync();
        Redirects.ToCurrentPageWithStatus(T("This browser is forgotten. Logging in here will ask for a code again."), HttpContext);
    }
}

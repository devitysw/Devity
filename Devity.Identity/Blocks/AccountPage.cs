namespace Devity.Identity.Blocks;

/// <summary>Which page a block is on, for apps that give pages their own icon or side text.</summary>
public enum AccountPage
{
    Login,
    LoginWith2fa,
    LoginWithRecoveryCode,
    Lockout,
    AccessDenied,
    InvalidUser,
    Register,
    RegisterConfirmation,
    ResendEmailConfirmation,
    ConfirmEmail,
    ConfirmEmailChange,
    ExternalLogin,
    ForgotPassword,
    ForgotPasswordConfirmation,
    ResetPassword,
    ResetPasswordConfirmation,
    InvalidPasswordReset,
    Profile,
    Email,
    ChangePassword,
    SetPassword,
    TwoFactorAuthentication,
    EnableAuthenticator,
    ResetAuthenticator,
    Disable2fa,
    GenerateRecoveryCodes,
    ExternalLogins,
    Passkeys,
    RenamePasskey,
    PersonalData,
    DeletePersonalData,
}

public enum AccountLinkKind
{
    LogIn,
    Register,
    ForgotPassword,
    ResendConfirmation,
    RecoveryCode,
}

/// <summary>A link to another account page. The app decides where it goes and what it looks like.</summary>
public sealed record AccountLink(AccountLinkKind Kind, string Text, string Href);

public enum AccountButtonKind
{
    Primary,
    Secondary,
    Danger,
    Passkey,
    ExternalLogin,
}

public enum AccountNoticeKind
{
    Info,
    Warning,
    Danger,
}

using Microsoft.AspNetCore.Components;

namespace Devity.Identity.Pages;

// Pages that only say something. They have no behaviour, but other pages lead to them, so every app needs them.

/// <summary>There were too many failed attempts.</summary>
[AccountPage("/Account/Lockout")]
public abstract class LockoutPage : ComponentBase;

/// <summary>Signed in, but not allowed to see the page.</summary>
[AccountPage("/Account/AccessDenied")]
public abstract class AccessDeniedPage : ComponentBase;

/// <summary>A link was sent if there is an account: say so without telling whether there is one.</summary>
[AccountPage("/Account/ForgotPasswordConfirmation", Feature = AccountFeature.Email)]
public abstract class ForgotPasswordConfirmationPage : ComponentBase;

/// <summary>The link to reset the password was damaged.</summary>
[AccountPage("/Account/InvalidPasswordReset", Feature = AccountFeature.Email)]
public abstract class InvalidPasswordResetPage : ComponentBase;

/// <summary>The password was changed; link to the login page.</summary>
[AccountPage("/Account/ResetPasswordConfirmation", Feature = AccountFeature.Email)]
public abstract class ResetPasswordConfirmationPage : ComponentBase;

/// <summary>The cookie belongs to an account that is gone; the status says so. Link to the login page.</summary>
[AccountPage("/Account/InvalidUser")]
public abstract class InvalidUserPage : AccountPageBase;

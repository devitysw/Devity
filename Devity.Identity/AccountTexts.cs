using System.Globalization;
using Microsoft.AspNetCore.Identity;

namespace Devity.Identity;

/// <summary>
/// The texts of the account pages. The English text is the key; a text without a translation, such as one the app
/// passes in, comes back as it is.
/// </summary>
public sealed class AccountTexts(DevityIdentityOptions options)
{
    private readonly CultureInfo? _fixed = options.Culture is null ? null : CultureInfo.GetCultureInfo(options.Culture);

    public string Language => (_fixed ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName;

    public string this[string text] =>
        options.Texts.TryGetValue(text, out var own) ? own
        : Language == "sk" && SlovakTexts.All.TryGetValue(text, out var slovak) ? slovak
        : text;

    public string Format(string text, params object?[] arguments) => string.Format(CultureInfo.CurrentCulture, this[text], arguments);
}

/// <summary>Identity's own errors, such as "Passwords must be at least 8 characters.", in the language of the account pages.</summary>
public sealed class AccountErrorDescriber(AccountTexts texts) : IdentityErrorDescriber
{
    private IdentityError Error(string code, string text, params object?[] arguments) =>
        new() { Code = code, Description = texts.Format(text, arguments) };

    public override IdentityError DefaultError() => Error(nameof(DefaultError), "Something went wrong. Please try again.");
    public override IdentityError ConcurrencyFailure() => Error(nameof(ConcurrencyFailure), "Your account was changed in the meantime. Please try again.");
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "Incorrect password.");
    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "This link is not valid or has expired.");
    public override IdentityError RecoveryCodeRedemptionFailed() => Error(nameof(RecoveryCodeRedemptionFailed), "Invalid recovery code.");
    public override IdentityError LoginAlreadyAssociated() => Error(nameof(LoginAlreadyAssociated), "This login belongs to another account.");
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), "The username {0} can only contain letters or digits.", userName);
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "The email {0} is not valid.", email);
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "The username {0} is already taken.", userName);
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "The email {0} is already taken.", email);
    public override IdentityError UserAlreadyHasPassword() => Error(nameof(UserAlreadyHasPassword), "Your account already has a password.");
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), "The password must have at least {0} characters.", length);
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Error(nameof(PasswordRequiresUniqueChars), "The password must use at least {0} different characters.", uniqueChars);
    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "The password must have a character that is not a letter or digit.");
    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "The password must have a digit.");
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "The password must have a lowercase letter.");
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "The password must have an uppercase letter.");
}

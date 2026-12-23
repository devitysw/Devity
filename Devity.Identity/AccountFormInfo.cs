using Microsoft.AspNetCore.Components;

namespace Devity.Identity;

/// <summary>
/// A form of an account page, for <c>&lt;AccountForm For="..."&gt;</c>: its name, what it submits to, its validation and
/// hidden fields. The page writes only the visible fields and the button.
/// </summary>
public sealed class AccountFormInfo
{
    internal AccountFormInfo() { }

    /// <summary>The name the server tells forms apart by.</summary>
    internal string? Name { get; init; }

    internal object? Model { get; init; }
    internal EventCallback Submit { get; init; }

    /// <summary>The address it posts to; null when the page itself handles it.</summary>
    internal string? Action { get; init; }

    internal IReadOnlyDictionary<string, string?> Hidden { get; init; } = new Dictionary<string, string?>();

    /// <summary>Properties of the model that the form doesn't ask for.</summary>
    internal IReadOnlyCollection<string> Skip { get; init; } = [];

    /// <summary>Whether what was submitted has to be valid; null when always.</summary>
    internal Func<bool>? NeedsValidation { get; init; }

    internal static AccountFormInfo PostTo(string address, Dictionary<string, string?>? hidden = null) =>
        new() { Action = address, Hidden = hidden ?? [] };
}

/// <summary>The result of the last action, on this page or the one before.</summary>
public sealed record AccountStatus(string Text, bool IsError);

/// <summary>An external login to choose, with the form that starts it.</summary>
public sealed class ExternalLoginOption
{
    internal ExternalLoginOption() { }

    /// <summary>The provider's scheme, such as <c>Google</c>, for its icon.</summary>
    public required string Scheme { get; init; }

    /// <summary>The provider's name for people.</summary>
    [AccountPart] public required string Name { get; init; }

    [AccountPart] public required AccountFormInfo Form { get; init; }
}

/// <summary>An external login that belongs to the account.</summary>
public sealed class LinkedLogin
{
    internal LinkedLogin() { }

    public required string Scheme { get; init; }

    [AccountPart] public required string Name { get; init; }

    /// <summary>Null when it is the only way to log in.</summary>
    [AccountPart] public AccountFormInfo? RemoveForm { get; init; }
}

public sealed class AccountPasskey
{
    internal AccountPasskey() { }

    /// <summary>Null when it has none.</summary>
    [AccountPart] public string? Name { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    [AccountPart] public required string RenameUrl { get; init; }
    [AccountPart] public required AccountFormInfo DeleteForm { get; init; }
}

/// <summary>What <c>&lt;PasskeyButton For="..."&gt;</c> asks the browser for.</summary>
public sealed class PasskeyPrompt
{
    internal PasskeyPrompt() { }

    /// <summary>Makes a new passkey; otherwise it asks for an existing one.</summary>
    internal bool IsCreate { get; init; }

    /// <summary>The form field for the answer: <c>{Name}.CredentialJson</c> or <c>{Name}.Error</c>.</summary>
    internal string Name { get; init; } = "";

    internal string? EmailName { get; init; }
}

using Microsoft.AspNetCore.Identity;

namespace Devity.Identity;

/// <summary>How an app sets up the account pages: <c>AddDevityIdentity&lt;TUser&gt;(o =&gt; ...)</c>.</summary>
public sealed class DevityIdentityOptions
{
    /// <summary>The app's name: shown by authenticator apps and in the package's e-mails. Required.</summary>
    public string AppName { get; set; } = "";

    /// <summary>ASP.NET Core Identity's own options: password rules, lockout, confirmed accounts, schema version.</summary>
    public IdentityOptions Identity { get; } = new();

    /// <summary>Whether wrong passwords count towards locking the account (<see cref="LockoutOptions"/>). On by default.</summary>
    public bool LockoutOnFailure { get; set; } = true;

    /// <summary>
    /// Whether people can use passkeys. Unset: yes when the app uses Identity schema version 3, which has the table for them.
    /// </summary>
    public bool? Passkeys { get; set; }

    internal bool UsePasskeys => Passkeys ?? Identity.Stores.SchemaVersion >= IdentitySchemaVersions.Version3;

    /// <summary>How many passkeys one account can have.</summary>
    public int MaxPasskeys { get; set; } = 100;

    /// <summary>
    /// Whether new accounts can be made, also through an external login. To let only some people in, override
    /// <see cref="AccountEvents{TUser}.RefuseAsync"/> instead.
    /// </summary>
    public bool RegistrationOpen { get; set; } = true;

    /// <summary>
    /// The address used for links in e-mails, such as <c>https://example.com</c>. Unset: the address of the request,
    /// which is only safe when <c>AllowedHosts</c> or the proxy accepts nothing but the app's own host names.
    /// </summary>
    public string? PublicOrigin { get; set; }

    /// <summary>The language of the messages from the package, such as <c>sk</c>. Unset: the request's UI culture. English and Slovak are built in.</summary>
    public string? Culture { get; set; }

    /// <summary>
    /// Replacement texts. The key is the English text as it stands in the package; the value is used in every language.
    /// </summary>
    public Dictionary<string, string> Texts { get; } = [];
}

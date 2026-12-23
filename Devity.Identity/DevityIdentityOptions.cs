using Devity.Identity.Blocks;
using Devity.Identity.Defaults;
using Microsoft.AspNetCore.Components;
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

    /// <summary>The language of the account pages, such as <c>sk</c>. Unset: the request's UI culture. English and Slovak are built in.</summary>
    public string? Culture { get; set; }

    /// <summary>
    /// Replacement texts. The key is the English text as it stands in the package; the value is used in every language.
    /// </summary>
    public Dictionary<string, string> Texts { get; } = [];

    /// <summary>The browser tab's title, where <c>{0}</c> is the page's name: <c>"{0} - My app"</c>.</summary>
    public string TitleFormat { get; set; } = "{0}";

    /// <summary>The CSS class of every form.</summary>
    public string? FormClass { get; set; }

    /// <summary>The CSS class of every paragraph.</summary>
    public string? TextClass { get; set; }

    /// <summary>The CSS class around several buttons next to each other.</summary>
    public string? ActionsClass { get; set; }

    internal Dictionary<Type, Type> Blocks { get; } = new()
    {
        [typeof(AccountFrame)] = typeof(DefaultFrame),
        [typeof(AccountSection)] = typeof(DefaultSection),
        [typeof(AccountField)] = typeof(DefaultField),
        [typeof(AccountCheckbox)] = typeof(DefaultCheckbox),
        [typeof(AccountButton)] = typeof(DefaultButton),
        [typeof(AccountStatus)] = typeof(DefaultStatus),
        [typeof(AccountNotice)] = typeof(DefaultNotice),
        [typeof(AccountItem)] = typeof(DefaultItem),
        [typeof(AccountRecoveryCodes)] = typeof(DefaultRecoveryCodes),
        [typeof(AccountAuthenticatorKey)] = typeof(DefaultAuthenticatorKey),
    };

    /// <summary>
    /// Draws a block with the app's own component: <c>o.Draw&lt;AccountField, MyField&gt;()</c>. A block that isn't
    /// replaced is plain HTML with class names starting with <c>account-</c>.
    /// </summary>
    public DevityIdentityOptions Draw<TBlock, TComponent>()
        where TBlock : ComponentBase
        where TComponent : TBlock
    {
        if (!Blocks.ContainsKey(typeof(TBlock)))
            throw new ArgumentException($"{typeof(TBlock).Name} is not one of the account pages' blocks.");

        Blocks[typeof(TBlock)] = typeof(TComponent);
        return this;
    }

    internal Type RegisterInputType { get; private set; } = typeof(RegisterInput);
    internal Type? RegisterFieldsType { get; private set; }

    /// <summary>
    /// Adds the app's own fields to registration, also after an external login. <typeparamref name="TInput"/> holds
    /// their values and validation; <typeparamref name="TFields"/> draws them. Save the values in
    /// <see cref="AccountEvents{TUser}"/>.
    /// </summary>
    public DevityIdentityOptions RegisterWith<TInput, TFields>()
        where TInput : RegisterInput, new()
        where TFields : RegisterFields<TInput>
    {
        RegisterInputType = typeof(TInput);
        RegisterFieldsType = typeof(TFields);
        return this;
    }
}

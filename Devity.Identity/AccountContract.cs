namespace Devity.Identity;

// What an app's account pages must have. Devity.Analyzers reads these attributes when the app is built: DEVITY009 names a
// page that is missing, DEVITY010 a part that a page doesn't use. So a page or part added here stops the build of every
// app that doesn't have it yet, instead of the apps drifting apart.

/// <summary>What an app can go without; see <see cref="WithoutAccountFeatureAttribute"/>.</summary>
public enum AccountFeature
{
    None,
    Passkeys,
    ExternalLogins,

    /// <summary>People making their own accounts.</summary>
    Registration,

    /// <summary>E-mails to users: confirming an address, a forgotten password.</summary>
    Email,
}

/// <summary>
/// The app doesn't have this feature, so its pages and parts aren't required:
/// <c>[assembly: WithoutAccountFeature(AccountFeature.Passkeys, "Why")]</c>. The app doesn't start when the feature is
/// on after all.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class WithoutAccountFeatureAttribute(AccountFeature feature, string reason) : Attribute
{
    public AccountFeature Feature { get; } = feature;
    public string Reason { get; } = reason;
}

/// <summary>A page every app must have, at this address.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AccountPageAttribute(string route) : Attribute
{
    public string Route { get; } = route;

    /// <summary>Only required in apps with this feature.</summary>
    public AccountFeature Feature { get; set; }

    /// <summary>Fields the page doesn't have to show, such as <c>Input.Code</c>.</summary>
    public string[] Skip { get; set; } = [];
}

/// <summary>Something the page's markup must use. On a property of a list's items, each item's markup must.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class AccountPartAttribute : Attribute
{
    /// <summary>Only required in apps with this feature.</summary>
    public AccountFeature Feature { get; set; }

    /// <summary>It is a form's model: the page must have a field for each of its properties, the app's own included.</summary>
    public bool Fields { get; set; }
}

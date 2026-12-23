using System.Reflection;
using Devity.Identity;

namespace Devity.Tests.Identity;

/// <summary>The README lists the pages and parts every app must have, as marked in the code.</summary>
public class AccountPagesReadmeTest
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;

    [Test]
    public void TheTableMatchesTheCode()
    {
        var rows = typeof(AccountPageAttribute).Assembly.GetTypes()
            .Select(type => (type, page: type.GetCustomAttribute<AccountPageAttribute>(false)))
            .Where(x => x.page is not null)
            .OrderBy(x => x.page!.Route.StartsWith("/Account/Manage")).ThenBy(x => x.page!.Route, StringComparer.Ordinal)
            .Select(x => $"| `{x.page!.Route}` | `{NameOf(x.type)}` | {string.Join(", ", PartsOf(x.type))} | {Feature(x.page.Feature)} |");
        var table = "| Address | Class | Parts | Only with |\n| --- | --- | --- | --- |\n" + string.Join("\n", rows).Replace("|  |", "| |");

        var readme = File.ReadAllText(Path.Combine(Root(), "Devity.Identity", "README.md")).Replace("\r\n", "\n");

        Assert.That(readme.Contains(table), $"Put this table in Devity.Identity/README.md:\n{table}");
    }

    private static IEnumerable<string> PartsOf(Type type) =>
        from property in type.GetProperties(Members)
        let part = property.GetCustomAttribute<AccountPartAttribute>()
        where part is not null
        orderby property.Name
        select $"`{property.Name}{(part.Fields ? ".*" : "")}`{(part.Feature == AccountFeature.None ? "" : $" ({Feature(part.Feature)})")}";

    private static string Feature(AccountFeature feature) => feature switch
    {
        AccountFeature.None => "",
        AccountFeature.ExternalLogins => "external logins",
        AccountFeature.Email => "e-mail",
        _ => feature.ToString().ToLowerInvariant(),
    };

    private static string NameOf(Type type) => type.IsGenericType
        ? $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(x => x.Name))}>"
        : type.Name;

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "Devity.Identity", "README.md")))
            folder = folder.Parent;
        return folder.FullName;
    }
}

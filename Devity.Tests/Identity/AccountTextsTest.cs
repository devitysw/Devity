using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Devity.Identity;

namespace Devity.Tests.Identity;

[Parallelizable(ParallelScope.All)]
public class AccountTextsTest
{
    private static string Source([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "Devity.Identity"));

    [Test]
    public void EveryText_HasASlovakTranslation()
    {
        var used = Directory.EnumerateFiles(Source(), "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".razor") || file.EndsWith(".cs"))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !file.EndsWith("SlovakTexts.cs"))
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), """T\("(?<text>[^"]+)"|T\(\w+ \? "(?<text>[^"]+)" : "(?<text>[^"]+)"|[tT]exts\["(?<text>[^"]+)"\]|Fail\("(?<text>[^"]+)"|Error\(nameof\(\w+\), "(?<text>[^"]+)"|SendAsync\(\w+, link, "(?<text>[^"]+)", "(?<text>[^"]+)", "(?<text>[^"]+)"|Display\(Name = "(?<text>[^"]+)"|ErrorMessage = "(?<text>[^"]+)"|const string (?:SendFailed|TooMany) = "(?<text>[^"]+)"|Say\(AccountPage\.\w+, "(?<text>[^"]+)", (?:null|\s*"(?<text>[^"]+)")""")
                .SelectMany(match => match.Groups["text"].Captures.Select(capture => capture.Value)))
            .Distinct().ToArray();

        Assert.That(used, Has.Length.GreaterThan(120), "The search still finds the texts.");
        Assert.That(used.Where(text => !SlovakTexts.All.ContainsKey(text)), Is.Empty, "Missing in SlovakTexts.cs");
    }

    [Test]
    public void Translations_KeepThePlaceholders()
    {
        static string[] Placeholders(string text) => [.. Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Distinct().Order()];

        foreach (var (english, slovak) in SlovakTexts.All)
            Assert.That(Placeholders(slovak), Is.SubsetOf(Placeholders(english)), english);
    }

    [Test]
    public async Task Slovak_CoversThePage_TheValidation_AndIdentitysErrors()
    {
        using var app = new SampleApp(o => o.Culture = "sk");
        await app.AddUserAsync();
        var browser = app.Open();
        await browser.GoAsync("/Account/Login");
        Assert.That(browser.Page.QuerySelector("h1")!.TextContent, Is.EqualTo("Prihlásiť sa"));
        await browser.SubmitAsync("login");
        Assert.That(browser.Errors, Is.EqualTo(new[] { "Vyplňte pole E-mail.", "Vyplňte pole Heslo." }));

        browser = await app.LogInAsync();
        await browser.GoAsync("/Account/Manage/ChangePassword");
        await browser.SubmitAsync("change-password", new()
        {
            ["Input.OldPassword"] = SampleApp.Password, ["Input.NewPassword"] = "short", ["Input.ConfirmPassword"] = "short",
        });
        Assert.That(browser.Alert, Is.EqualTo("Minimálny počet znakov hesla: 8. Heslo musí obsahovať číslicu."));

        // The message after a redirect travels in a cookie, with its accents.
        await browser.GoAsync("/Account/Manage");
        await browser.SubmitAsync("profile", new() { ["Input.PhoneNumber"] = "123" });
        Assert.That(browser.Alert, Is.EqualTo("Váš profil je uložený."));
    }

    [Test]
    public async Task AnApp_CanReplaceSingleTexts()
    {
        using var app = new SampleApp(o => o.Texts["Log in"] = "Come in");
        var browser = app.Open();
        await browser.GoAsync("/Account/Login");
        Assert.That(browser.Page.QuerySelector("h1")!.TextContent, Is.EqualTo("Come in"));
        Assert.That(browser.Page.Title, Is.EqualTo("Come in - Devity sample"));
    }
}

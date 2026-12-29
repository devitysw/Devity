using System.Collections.Immutable;
using Devity.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Devity.Tests.Sdk;

/// <summary>
/// The check that an app's account pages are complete, over pages written the way Razor compiles them and the real
/// Devity.Identity. Devity.IdentityTest runs it over real Razor output on every build: it has every page, so it fails
/// to build when one is missing.
/// </summary>
[Parallelizable(ParallelScope.All)]
public class DevityAccountPagesAnalyzerTest
{
    // Everything but login and registration is left out here; the tests look at these two.
    private const string Login = """
        [Route("/Account/Login")]
        /*EXCLUDED*/[ExcludeFromInteractiveRouting]
        public class Login : LoginPage<User>
        {
            protected override void BuildRenderTree(RenderTreeBuilder builder)
            {
                builder.AddContent(0, Status?.Text);
                builder.OpenComponent<AccountForm>(1);
                builder.AddComponentParameter(2, "For", LogInForm);
                builder.AddComponentParameter(3, "ChildContent", (RenderFragment)(form =>
                {
                    form.AddContent(0, Input.Email);
                    form.AddContent(1, Input.Password);
                    form.AddContent(2, Input.RememberMe);
                    form.OpenComponent<PasskeyButton>(3);
                    /*PASSKEY*/form.AddComponentParameter(4, "For", Passkey);
                    form.CloseComponent();
                }));
                builder.CloseComponent();
                builder.AddContent(5, ForgotPasswordUrl + RegisterUrl + ResendConfirmationUrl);
                foreach (var login in ExternalLogins)
                {
                    builder.AddContent(6, login.Name);
                    /*FORM*/builder.AddContent(7, login.Form);
                }
            }
        }
        """;

    private const string Register = """
        public class OwnInput : RegisterInput
        {
            public string Nickname { get; set; } = "";
            public string Shown => Nickname;
        }

        public class OwnFields : ComponentBase
        {
            [Parameter] public OwnInput Input { get; set; } = null!;

            protected override void BuildRenderTree(RenderTreeBuilder builder)
            {
                /*NICKNAME*/builder.AddContent(0, Input.Nickname);
            }
        }

        [Route("/Account/Register")]
        [ExcludeFromInteractiveRouting]
        public class Register : RegisterPage<User, OwnInput>
        {
            protected override void BuildRenderTree(RenderTreeBuilder builder)
            {
                builder.AddContent(0, Status?.Text + LogInUrl + PasswordLength + Input.Email + Input.Password + Input.ConfirmPassword);
                builder.AddContent(1, RegisterForm);
                builder.OpenComponent<OwnFields>(2);
                builder.AddComponentParameter(3, "Input", Input);
                builder.CloseComponent();
                foreach (var login in ExternalLogins)
                    builder.AddContent(4, login.Name + login.Form);
            }
        }
        """;

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string login = Login, string register = Register, string more = "", bool checks = true)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path) is var name
                && (name.StartsWith("System.") || name.StartsWith("Microsoft.") || name is "Devity.Identity.dll" or "netstandard.dll" or "mscorlib.dll"))
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("App",
            [
                CSharpSyntaxTree.ParseText("""
                    using Devity.Identity;
                    using Devity.Identity.Pages;
                    using Microsoft.AspNetCore.Components;
                    using Microsoft.AspNetCore.Components.Rendering;

                    """ + more + "\npublic class User : Microsoft.AspNetCore.Identity.IdentityUser;\n" + login + register, path: "Pages.cs"),
                CSharpSyntaxTree.ParseText("System.Console.WriteLine();", path: "Program.cs"),
            ],
            references, new CSharpCompilationOptions(OutputKind.ConsoleApplication));
        Assert.That(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty, "the test app itself must compile");

        return await compilation
            .WithAnalyzers([new DevityAccountPagesAnalyzer()],
                new AnalyzerOptions([], new Options(new() { ["build_property.DevityAppChecks"] = checks ? "true" : "" })))
            .GetAnalyzerDiagnosticsAsync();
    }

    /// <summary>What is said about login and registration; every test app lacks the other pages.</summary>
    private static string[] AboutThePages(ImmutableArray<Diagnostic> diagnostics) =>
        [.. diagnostics.Select(d => $"{d.Id} {d.GetMessage()}").Where(text => !text.Contains("The app has no page")).Order()];

    private static string[] MissingPages(ImmutableArray<Diagnostic> diagnostics) =>
        [.. diagnostics.Where(d => d.Id == "DEVITY009").Select(d => d.GetMessage()).Where(text => text.StartsWith("The app has no page")).Select(text => text.Split('"')[1])];

    [Test]
    public async Task CompletePages_HaveNoErrors() => Assert.That(AboutThePages(await AnalyzeAsync()), Is.Empty);

    [Test]
    public async Task OutsideDevitySdk_NothingIsChecked() => Assert.That(await AnalyzeAsync(login: "", checks: false), Is.Empty);

    [Test]
    public async Task AMissingPage_IsDevity009()
    {
        var diagnostics = await AnalyzeAsync(login: "");

        Assert.That(MissingPages(diagnostics), Does.Contain("/Account/Login").And.Contains("/Account/Lockout").And.Contains("/Account/Manage"));
        Assert.That(MissingPages(diagnostics), Has.None.EqualTo("/Account/Register"));
        Assert.That(diagnostics.Select(d => d.Severity), Is.All.EqualTo(DiagnosticSeverity.Error));
        Assert.That(diagnostics.Select(d => d.GetMessage()), Has.One.EqualTo("The app has no page \"/Account/Login\": add one with @inherits LoginPage<TUser>"));
    }

    [Test]
    public async Task APageWithItsOwnCopyOfTheBehaviour_IsDevity009_UnlessItSaysWhy()
    {
        const string own = """[Route("/Account/Login")] /*WHY*/ public class Login : ComponentBase;""";

        Assert.That(AboutThePages(await AnalyzeAsync(own)), Has.One.StartsWith("DEVITY009 Login (\"/Account/Login\") must have @inherits LoginPage<TUser>"));
        Assert.That(AboutThePages(await AnalyzeAsync(own.Replace("/*WHY*/",
            """[System.Diagnostics.CodeAnalysis.SuppressMessage("Devity", "DEVITY009", Justification = "Test")]"""))), Is.Empty);
    }

    [Test]
    public async Task AWrongAddress_OrAnInteractivePage_IsDevity009()
    {
        Assert.That(AboutThePages(await AnalyzeAsync(Login.Replace("/Account/Login", "/login"))), Has.One.Contains("must have @page \"/Account/Login\""));
        Assert.That(AboutThePages(await AnalyzeAsync(Login.Replace("/*EXCLUDED*/", "//"))), Has.One.Contains("[ExcludeFromInteractiveRouting]"));
    }

    [Test]
    public async Task APartThatIsNotUsed_IsDevity010()
    {
        Assert.That(AboutThePages(await AnalyzeAsync(Login.Replace("/*PASSKEY*/", "//"))), Has.One.StartsWith("DEVITY010 Login doesn't use Passkey:"));
        Assert.That(AboutThePages(await AnalyzeAsync(Login.Replace("/*PASSKEY*/", "form.AddContent(9, nameof(Passkey));//"))), Has.One.Contains("Passkey"), "Its name alone is not enough.");
        Assert.That(AboutThePages(await AnalyzeAsync(Login.Replace("form.AddContent(1, Input.Password);", ""))), Has.One.StartsWith("DEVITY010 Login doesn't use Input.Password:"));
        Assert.That(AboutThePages(await AnalyzeAsync(Login.Replace("/*FORM*/", "//"))), Has.One.StartsWith("DEVITY010 Login doesn't use Form of ExternalLogins:"));
    }

    [Test]
    public async Task TheAppsOwnFields_AreRequiredToo_AlsoInItsComponents() =>
        Assert.That(AboutThePages(await AnalyzeAsync(register: Register.Replace("/*NICKNAME*/", "//"))), Has.One.StartsWith("DEVITY010 Register doesn't use Input.Nickname:"));

    [Test]
    public async Task WithoutAFeature_ItsPagesAndPartsAreNotRequired()
    {
        const string without = """[assembly: WithoutAccountFeature(AccountFeature.Passkeys, "Test")]""";
        var diagnostics = await AnalyzeAsync(Login.Replace("/*PASSKEY*/", "//"), more: without);

        Assert.That(AboutThePages(diagnostics), Is.Empty);
        Assert.That(MissingPages(diagnostics), Has.None.Contains("Passkey"));
        Assert.That(MissingPages(await AnalyzeAsync()), Does.Contain("/Account/Manage/Passkeys").And.Contains("/Account/Manage/RenamePasskey/{Id}"));
    }

    private sealed class Options(Dictionary<string, string> values) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Values(values);
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;

        private sealed class Values(Dictionary<string, string> values) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value) => values.TryGetValue(key, out value);
        }
    }
}

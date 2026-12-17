using System.Collections.Immutable;
using Devity.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Devity.Tests.Sdk;

/// <summary>
/// The SDK's production checks, run over small apps written the way Razor compiles .razor files: @page is
/// [Route], @attribute stays an attribute, @layout is [Layout], and a component in markup is
/// builder.OpenComponent&lt;T&gt;(). Devity.BlazorTest runs them over real Razor output on every build.
/// </summary>
public class DevityAppAnalyzerTest
{
    private const string Program = """
        var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(args);
        Devity.Hosting.DevityDefaultsExtensions.AddDevityDefaults(builder/*OPTIONS*/);
        var app = builder.Build();
        /*USE*/Devity.Hosting.DevityDefaultsExtensions.UseDevityDefaults(app);
        app.Run();
        """;

    private const string Components = """
        using Devity.Blazor;
        using Microsoft.AspNetCore.Components;
        using Microsoft.AspNetCore.Components.Rendering;

        [Route("/Error")]
        /*ERROR-ANON*/[Microsoft.AspNetCore.Authorization.AllowAnonymous]
        [ExcludeFromInteractiveRouting]
        public class Error : ComponentBase { }

        [Route("/not-found")]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        [ExcludeFromInteractiveRouting]
        public class NotFound : ComponentBase { }

        public class App : ComponentBase
        {
            protected override void BuildRenderTree(RenderTreeBuilder builder)
            {
                /*MODAL*/builder.OpenComponent<DevityReconnectModal>(0);
                builder.CloseComponent();
                builder.OpenComponent<RouteView>(1);
                builder.AddComponentParameter(2, "DefaultLayout", typeof(MainLayout));
                builder.CloseComponent();
            }
        }

        public class MainLayout : LayoutComponentBase
        {
            protected override void BuildRenderTree(RenderTreeBuilder builder)
            {
                builder.OpenComponent<Wrapper>(0);
                builder.AddComponentParameter(1, "ChildContent", (RenderFragment)(inner =>
                {
                    /*BOUNDARY*/inner.OpenComponent<DevityErrorBoundary>(0);
                    inner.CloseComponent();
                }));
                builder.CloseComponent();
            }
        }

        public class Wrapper : ComponentBase { }

        // Only static pages use it, so it needs no error boundary.
        public class StaticLayout : LayoutComponentBase { }

        [Route("/about")]
        [Layout(typeof(StaticLayout))]
        [ExcludeFromInteractiveRouting]
        public class About : ComponentBase { }

        // What Razor emits for @rendermode InteractiveServer on a page.
        /*LIVE*/[Route("/live")]
        [Live.ServerMode]
        public class Live : ComponentBase
        {
            protected override void BuildRenderTree(RenderTreeBuilder builder)
            {
                /*LIVE-BOUNDARY*/builder.OpenComponent<DevityErrorBoundary>(0);
                builder.CloseComponent();
            }

            private sealed class ServerMode : RenderModeAttribute
            {
                public override IComponentRenderMode Mode => Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer;
            }
        }
        """;

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        string program = Program,
        string components = Components,
        bool checks = true,
        bool blazor = true)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path) is var name
                && (name.StartsWith("System.") || name.StartsWith("Microsoft.") || name.StartsWith("Devity.")
                    || name is "netstandard.dll" or "mscorlib.dll"))
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "App",
            [
                CSharpSyntaxTree.ParseText(program, path: "Program.cs"),
                CSharpSyntaxTree.ParseText(components, path: "Components.cs"),
            ],
            references,
            new CSharpCompilationOptions(OutputKind.ConsoleApplication));

        var compileErrors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.That(compileErrors, Is.Empty, "the test app itself must compile");

        var options = new Options(new Dictionary<string, string>
        {
            ["build_property.DevityAppChecks"] = checks ? "true" : "",
            ["build_property.DevityBlazor"] = blazor ? "true" : "false",
        });
        return await compilation
            .WithAnalyzers([new DevityAppAnalyzer()], new AnalyzerOptions([], options))
            .GetAnalyzerDiagnosticsAsync();
    }

    private static string[] Ids(ImmutableArray<Diagnostic> diagnostics) =>
        diagnostics.Select(d => d.Id).Order().ToArray();

    [Test]
    public async Task AReadyApp_HasNoErrors()
    {
        Assert.That(await AnalyzeAsync(), Is.Empty);
    }

    [Test]
    public async Task OutsideDevitySdk_NothingIsChecked()
    {
        Assert.That(await AnalyzeAsync(Program.Replace("/*USE*/", "//"), checks: false), Is.Empty);
    }

    [Test]
    public async Task WithoutUseDevityDefaults_ItIsDevity001()
    {
        var diagnostics = await AnalyzeAsync(Program.Replace("/*USE*/", "//"));

        Assert.That(Ids(diagnostics), Is.EqualTo(new[] { "DEVITY001" }));
        Assert.That(diagnostics[0].GetMessage(), Does.Contain("app.UseDevityDefaults()"));
    }

    [Test]
    public async Task AnErrorPageThatNeedsSignIn_IsDevity002()
    {
        var diagnostics = await AnalyzeAsync(components: Components.Replace("/*ERROR-ANON*/", "//"));

        Assert.That(Ids(diagnostics), Is.EqualTo(new[] { "DEVITY002" }));
        Assert.That(diagnostics[0].GetMessage(), Does.Contain("needs @attribute [AllowAnonymous]"));
    }

    [Test]
    public async Task WithoutANotFoundPage_ItIsDevity003()
    {
        var components = Components.Replace("[Route(\"/not-found\")]", "");

        var diagnostics = await AnalyzeAsync(components: components);

        Assert.That(Ids(diagnostics), Is.EqualTo(new[] { "DEVITY003" }));
        Assert.That(diagnostics[0].GetMessage(), Does.StartWith("No page has @page \"/not-found\""));
    }

    [Test]
    public async Task AnotherErrorPath_IsTheOneChecked_AndNullSwitchesTheCheckOff()
    {
        var moved = await AnalyzeAsync(Program.Replace("/*OPTIONS*/", ", o => o.ErrorPath = \"/oops\""));
        Assert.That(moved.Single().GetMessage(), Does.StartWith("No page has @page \"/oops\""));

        var off = await AnalyzeAsync(
            Program.Replace("/*OPTIONS*/", ", o => o.ErrorPath = null"),
            Components.Replace("[Route(\"/Error\")]", ""));
        Assert.That(off, Is.Empty);
    }

    [Test]
    public async Task WithoutTheReconnectModal_ItIsDevity004()
    {
        Assert.That(Ids(await AnalyzeAsync(components: Components.Replace("/*MODAL*/", "//"))),
            Is.EqualTo(new[] { "DEVITY004" }));
    }

    [Test]
    public async Task AnInteractiveLayoutWithoutTheBoundary_IsDevity005_AStaticOneIsNot()
    {
        var diagnostics = await AnalyzeAsync(components: Components.Replace("/*BOUNDARY*/", "//"));

        Assert.That(Ids(diagnostics), Is.EqualTo(new[] { "DEVITY005" }));
        Assert.That(diagnostics[0].GetMessage(), Does.StartWith("The layout MainLayout"));
    }

    [Test]
    public async Task AnInteractivePageMakesItsLayoutNeedTheBoundary()
    {
        var components = Components.Replace(
            "[Layout(typeof(StaticLayout))]\n[ExcludeFromInteractiveRouting]",
            "[Layout(typeof(StaticLayout))]");

        var diagnostics = await AnalyzeAsync(components: components);

        Assert.That(diagnostics.Single().GetMessage(), Does.StartWith("The layout StaticLayout"));
    }

    [Test]
    public async Task ALayoutCanBeExcused_WithSuppressMessage()
    {
        var components = Components.Replace("/*BOUNDARY*/", "//").Replace(
            "public class MainLayout",
            "[System.Diagnostics.CodeAnalysis.SuppressMessage(\"Devity\", \"DEVITY005\", Justification = \"test\")]\npublic class MainLayout");

        Assert.That(await AnalyzeAsync(components: components), Is.Empty);
    }

    [Test]
    public async Task TheAppsOwnHttpsRedirection_IsDevity006_AWarning_UnlessDevitysIsOff()
    {
        var own = Program.Replace("app.Run();",
            "Microsoft.AspNetCore.Builder.HttpsPolicyBuilderExtensions.UseHttpsRedirection(app);\napp.Run();");

        var diagnostics = await AnalyzeAsync(own);
        Assert.That(Ids(diagnostics), Is.EqualTo(new[] { "DEVITY006" }));
        Assert.That(diagnostics[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
        Assert.That(diagnostics[0].Location.GetLineSpan().Path, Is.EqualTo("Program.cs"));

        Assert.That(await AnalyzeAsync(own.Replace("/*OPTIONS*/", ", o => o.HttpsRedirection = false")), Is.Empty);
        Assert.That(Ids(await AnalyzeAsync(own.Replace("/*OPTIONS*/", ", o => o.HttpsRedirection = true"))),
            Is.EqualTo(new[] { "DEVITY006" }));
    }

    [Test]
    public async Task APageWithItsOwnRenderModeAndNoBoundary_IsDevity007_AWarning()
    {
        var diagnostics = await AnalyzeAsync(components: Components.Replace("/*LIVE-BOUNDARY*/", "//"));

        Assert.That(Ids(diagnostics), Is.EqualTo(new[] { "DEVITY007" }));
        Assert.That(diagnostics[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
        Assert.That(diagnostics[0].GetMessage(), Does.StartWith("The page Live sets its own render mode"));
    }

    [Test]
    public async Task APageWithItsOwnRenderMode_CanBeExcused_WithSuppressMessage()
    {
        var components = Components.Replace("/*LIVE-BOUNDARY*/", "//").Replace("/*LIVE*/",
            "[System.Diagnostics.CodeAnalysis.SuppressMessage(\"Devity\", \"DEVITY007\", Justification = \"test\")]");

        Assert.That(await AnalyzeAsync(components: components), Is.Empty);
    }

    [Test]
    public async Task WithoutBlazor_OnlyTheDefaultsAreChecked()
    {
        var components = Components.Replace("/*MODAL*/", "//").Replace("/*BOUNDARY*/", "//")
            .Replace("[Route(\"/Error\")]", "");

        Assert.That(await AnalyzeAsync(components: components, blazor: false), Is.Empty);
    }

    // The MySQL provider's shape (Microting/Pomelo), without referencing it.
    private const string MySqlProvider = """

        namespace Microsoft.EntityFrameworkCore.Infrastructure
        {
            public class MySqlDbContextOptionsBuilder
            {
                public MySqlDbContextOptionsBuilder EnableRetryOnFailure() => this;
                public MySqlDbContextOptionsBuilder CommandTimeout(int seconds) => this;
                public MySqlDbContextOptionsBuilder ExecutionStrategy(System.Func<object, object> strategy) => this;
            }
        }

        namespace Microsoft.EntityFrameworkCore
        {
            public static class MySqlDbContextOptionsBuilderExtensions
            {
                public static object UseMySql(this object options, string connectionString,
                    System.Action<Infrastructure.MySqlDbContextOptionsBuilder>? mySqlOptionsAction = null) => options;
            }
        }

        // Devity.Hosting's extension, by name.
        public static class DevityRetryStub
        {
            public static Microsoft.EntityFrameworkCore.Infrastructure.MySqlDbContextOptionsBuilder EnableDevityRetryOnFailure(
                this Microsoft.EntityFrameworkCore.Infrastructure.MySqlDbContextOptionsBuilder b) => b;
        }

        public static class Db
        {
            public static void Configure(object options)
            {
                /*MYSQL*/
            }

            public static void Retry(Microsoft.EntityFrameworkCore.Infrastructure.MySqlDbContextOptionsBuilder mysql) =>
                mysql.EnableDevityRetryOnFailure();
        }
        """;

    [TestCase("Microsoft.EntityFrameworkCore.MySqlDbContextOptionsBuilderExtensions.UseMySql(options, \"cs\");")]
    [TestCase("Microsoft.EntityFrameworkCore.MySqlDbContextOptionsBuilderExtensions.UseMySql(options, \"cs\", null);")]
    [TestCase("Microsoft.EntityFrameworkCore.MySqlDbContextOptionsBuilderExtensions.UseMySql(options, \"cs\", m => m.CommandTimeout(60));")]
    [TestCase("Microsoft.EntityFrameworkCore.MySqlDbContextOptionsBuilderExtensions.UseMySql(options, \"cs\", m => m.EnableRetryOnFailure());")]
    public async Task UseMySqlWithoutRetry_IsDevity008_AWarning(string call)
    {
        var diagnostics = await AnalyzeAsync(components: Components + MySqlProvider.Replace("/*MYSQL*/", call));

        Assert.That(Ids(diagnostics), Is.EqualTo(new[] { "DEVITY008" }));
        Assert.That(diagnostics[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
    }

    [TestCase("Microsoft.EntityFrameworkCore.MySqlDbContextOptionsBuilderExtensions.UseMySql(options, \"cs\", m => m.EnableDevityRetryOnFailure());")]
    [TestCase("Microsoft.EntityFrameworkCore.MySqlDbContextOptionsBuilderExtensions.UseMySql(options, \"cs\", m => { m.CommandTimeout(60); m.EnableDevityRetryOnFailure(); });")]
    [TestCase("Microsoft.EntityFrameworkCore.MySqlDbContextOptionsBuilderExtensions.UseMySql(options, \"cs\", m => m.ExecutionStrategy(d => d));")]
    [TestCase("Microsoft.EntityFrameworkCore.MySqlDbContextOptionsBuilderExtensions.UseMySql(options, \"cs\", Retry);")]
    [TestCase("""
        #pragma warning disable DEVITY008
        Microsoft.EntityFrameworkCore.MySqlDbContextOptionsBuilderExtensions.UseMySql(options, "cs");
        #pragma warning restore DEVITY008
        """)]
    public async Task UseMySqlWithRetry_OrSuppressed_IsFine(string call)
    {
        Assert.That(await AnalyzeAsync(components: Components + MySqlProvider.Replace("/*MYSQL*/", call)), Is.Empty);
    }

    private sealed class Options(Dictionary<string, string> global) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Values(global);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Values([]);

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Values([]);

        private sealed class Values(Dictionary<string, string> values) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, out string value) =>
                values.TryGetValue(key, out value!);
        }
    }
}

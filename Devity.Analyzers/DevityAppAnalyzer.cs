using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Devity.Analyzers;

/// <summary>
/// What a Devity app must have before it is ready for production: the defaults, an error and a not-found page that
/// work for everyone, the reconnect dialog, and an error boundary in every layout of interactive pages. It looks at
/// the compiled app, including the code generated from .razor files, so it sees @page, @attribute, @layout and the
/// components used. Runs only in projects on Devity.Sdk (build property DevityAppChecks); the Blazor rules only when
/// DevityBlazor is true.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DevityAppAnalyzer : DiagnosticAnalyzer
{
    internal const string Category = "Devity";
    internal const string HelpLink = "https://github.com/devitysw/Devity/blob/main/Devity.Sdk/README.md#production-checks";

    public static readonly DiagnosticDescriptor MissingDefaults = new(
        "DEVITY001",
        "Call AddDevityDefaults and UseDevityDefaults",
        "The app never calls {0}: Devity's production defaults (error pages, forwarded headers, Data Protection keys, /healthz) are missing",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true, helpLinkUri: HelpLink,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor ErrorPage = new(
        "DEVITY002",
        "The error page must work for everyone",
        "{0}",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true, helpLinkUri: HelpLink,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor NotFoundPage = new(
        "DEVITY003",
        "The not-found page must work for everyone",
        "{0}",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true, helpLinkUri: HelpLink,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor MissingReconnectModal = new(
        "DEVITY004",
        "Use DevityReconnectModal",
        "No component renders <DevityReconnectModal>: after a deploy, users would see the framework's own reconnect UI and have to reload by hand. Put it in App.razor (it can wrap the app's own markup).",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true, helpLinkUri: HelpLink,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor MissingErrorBoundary = new(
        "DEVITY005",
        "Wrap the layout's @Body in DevityErrorBoundary",
        "The layout {0} is used by interactive pages but has no <DevityErrorBoundary>: a failing component would end the user's circuit instead of showing the app's error state",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true, helpLinkUri: HelpLink,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor OwnHttpsRedirection = new(
        "DEVITY006",
        "Leave the https redirect to UseDevityDefaults",
        "UseDevityDefaults redirects to https when the app serves https itself; behind nginx, which redirects itself, this call only logs \"Failed to determine the https port for redirect\". Remove it, or set HttpsRedirection = false in AddDevityDefaults to keep your own.",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true, helpLinkUri: HelpLink,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor InteractivePageWithoutBoundary = new(
        "DEVITY007",
        "An interactive page needs its own DevityErrorBoundary",
        "The page {0} sets its own render mode, so it runs as its own interactive root and the layout's error boundary, rendered statically, cannot catch its errors: a failure leaves the page blank. Render <DevityErrorBoundary> in the page around a child component that holds the page's logic, or make interactivity app-wide (<Routes @rendermode=\"…\" />).",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true, helpLinkUri: HelpLink,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor MySqlWithoutRetry = new(
        "DEVITY008",
        "Retry MySQL's transient errors and lost connections",
        "UseMySql without EnableDevityRetryOnFailure: while MySQL restarts (a NixOS upgrade does, for about half a minute) queries fail instead of waiting for it. EnableRetryOnFailure alone does not retry a connection lost in the middle of a request. Pass mysql => mysql.EnableDevityRetryOnFailure() (Devity.Hosting), and run code that opens its own transaction through Database.CreateExecutionStrategy().ExecuteAsync(…).",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true, helpLinkUri: HelpLink);

    private const string MySqlExtensions = "Microsoft.EntityFrameworkCore.MySqlDbContextOptionsBuilderExtensions";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(MissingDefaults, ErrorPage, NotFoundPage, MissingReconnectModal, MissingErrorBoundary, OwnHttpsRedirection, InteractivePageWithoutBoundary, MySqlWithoutRetry);

    public override void Initialize(AnalysisContext context)
    {
        // The .razor files compile to generated code, so that is where @page, @layout and the components are.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        var global = context.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
        if (!IsTrue(global, "build_property.DevityAppChecks"))
        {
            return;
        }

        var compilation = context.Compilation;
        var extensions = compilation.GetTypeByMetadataName("Devity.Hosting.DevityDefaultsExtensions");
        if (extensions is null)
        {
            // Devity.Hosting switched off on purpose (DevityImplicitReferences=false and no reference).
            return;
        }

        var types = new KnownTypes(compilation, IsTrue(global, "build_property.DevityBlazor"));
        var state = new State();

        context.RegisterOperationAction(c => OnInvocation(c, extensions, types, state), OperationKind.Invocation);
        context.RegisterOperationAction(c => OnAssignment(c, types, state), OperationKind.SimpleAssignment);
        context.RegisterOperationAction(c => OnTypeOf(c, types, state), OperationKind.TypeOf);
        context.RegisterSymbolAction(c => OnType(c, types, state), SymbolKind.NamedType);
        context.RegisterCompilationEndAction(c => End(c, types, state));
    }

    private static void OnInvocation(OperationAnalysisContext context, INamedTypeSymbol extensions, KnownTypes types, State state)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (SymbolEqualityComparer.Default.Equals(method.ContainingType, extensions))
        {
            lock (state)
            {
                if (method.Name == "AddDevityDefaults")
                {
                    state.AddCalled = true;
                    state.AddLocation ??= invocation.Syntax.GetLocation();
                }
                else if (method.Name == "UseDevityDefaults")
                {
                    state.UseCalled = true;
                }
            }

            return;
        }

        if (method.Name == "UseHttpsRedirection"
            && method.ContainingType?.ToDisplayString() == "Microsoft.AspNetCore.Builder.HttpsPolicyBuilderExtensions")
        {
            lock (state)
            {
                state.OwnHttpsRedirections.Add(invocation.Syntax.GetLocation());
            }

            return;
        }

        if (method.Name == "UseMySql" && method.ContainingType?.ToDisplayString() == MySqlExtensions)
        {
            if (!RetriesMySql(invocation))
            {
                context.ReportDiagnostic(Diagnostic.Create(MySqlWithoutRetry, invocation.Syntax.GetLocation()));
            }

            return;
        }

        // What Razor emits for <Component>: builder.OpenComponent<Component>(sequence).
        if (method.Name != "OpenComponent" || method.TypeArguments.Length != 1 || !types.Blazor)
        {
            return;
        }

        var component = method.TypeArguments[0];
        lock (state)
        {
            if (DerivesFrom(component, types.ReconnectModal))
            {
                state.ReconnectModalUsed = true;
            }

            if (DerivesFrom(component, types.ErrorBoundary) && context.ContainingSymbol.ContainingType is { } owner)
            {
                state.TypesWithErrorBoundary.Add(owner.OriginalDefinition);
            }
        }
    }

    /// <summary>
    /// Whether a UseMySql call sets an execution strategy: its MySQL options lambda calls EnableDevityRetryOnFailure or
    /// ExecutionStrategy. The provider's own EnableRetryOnFailure does not count: it gives up on a connection lost
    /// in the middle of a request. Options passed some other way (a method group, a variable) are given the benefit of the doubt.
    /// </summary>
    private static bool RetriesMySql(IInvocationOperation invocation)
    {
        var options = invocation.Arguments.FirstOrDefault(a =>
            a.Parameter?.Type is INamedTypeSymbol { Name: "Action", TypeArguments.Length: 1 } action
            && action.TypeArguments[0].Name == "MySqlDbContextOptionsBuilder");
        if (options is null || options.ArgumentKind == ArgumentKind.DefaultValue || options.Value.ConstantValue is { HasValue: true, Value: null })
        {
            return false;
        }

        if (options.Value.Syntax is not (LambdaExpressionSyntax or AnonymousMethodExpressionSyntax))
        {
            return true;
        }

        return options.Value.Syntax.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(call =>
            (call.Expression switch
            {
                MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
                IdentifierNameSyntax name => name.Identifier.ValueText,
                _ => null,
            }) is "EnableDevityRetryOnFailure" or "ExecutionStrategy");
    }

    private static void OnAssignment(OperationAnalysisContext context, KnownTypes types, State state)
    {
        var assignment = (ISimpleAssignmentOperation)context.Operation;
        if (assignment.Target is not IPropertyReferenceOperation property
            || !SymbolEqualityComparer.Default.Equals(property.Property.ContainingType, types.Options))
        {
            return;
        }

        var value = assignment.Value.ConstantValue;
        if (property.Property.Name == "HttpsRedirection")
        {
            lock (state)
            {
                // Off on purpose, or set from something that is not a constant: the app's own redirect is its choice.
                state.HttpsRedirectionOff |= !(value.HasValue && value.Value is true);
            }

            return;
        }

        var path = value.HasValue ? new PathSetting(known: true, value.Value as string) : PathSetting.Unknown;
        lock (state)
        {
            if (property.Property.Name == "ErrorPath")
            {
                state.ErrorPath = path;
            }
            else if (property.Property.Name == "NotFoundPath")
            {
                state.NotFoundPath = path;
            }
        }
    }

    private static void OnTypeOf(OperationAnalysisContext context, KnownTypes types, State state)
    {
        // typeof(SomeLayout) in code, e.g. <RouteView DefaultLayout="typeof(MainLayout)">: pages without @layout get it.
        var typeOf = (ITypeOfOperation)context.Operation;
        if (types.LayoutBase is null
            || !DerivesFrom(typeOf.TypeOperand, types.LayoutBase)
            || typeOf.Syntax.AncestorsAndSelf().OfType<AttributeSyntax>().Any())
        {
            return;
        }

        lock (state)
        {
            state.LayoutsReferencedInCode.Add(typeOf.TypeOperand.OriginalDefinition);
        }
    }

    private static void OnType(SymbolAnalysisContext context, KnownTypes types, State state)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || type.IsAbstract)
        {
            return;
        }

        var routes = new List<string>();
        Location? routeLocation = null;
        INamedTypeSymbol? layout = null;
        bool allowAnonymous = false, excluded = false, ownRenderMode = false;
        foreach (var attribute in type.GetAttributes())
        {
            var attributeClass = attribute.AttributeClass;
            if (Is(attributeClass, types.Route) && attribute.ConstructorArguments.FirstOrDefault().Value is string template)
            {
                routes.Add(template);
            }
            else if (Is(attributeClass, types.Layout) && attribute.ConstructorArguments.FirstOrDefault().Value is INamedTypeSymbol layoutType)
            {
                layout = layoutType.OriginalDefinition;
            }
            else if (Is(attributeClass, types.AllowAnonymous))
            {
                allowAnonymous = true;
            }
            else if (Is(attributeClass, types.ExcludeFromInteractiveRouting))
            {
                excluded = true;
            }
            else if (attributeClass is not null && DerivesFrom(attributeClass, types.RenderModeAttribute))
            {
                // What Razor emits for @rendermode on a component: a nested RenderModeAttribute subclass.
                ownRenderMode = true;
            }
        }

        lock (state)
        {
            if (routes.Count > 0)
            {
                routeLocation = RazorFileLocation(type, context.CancellationToken);
                state.Pages.Add(new Page(type, routes, routeLocation, layout, allowAnonymous, excluded, ownRenderMode));
            }

            if (types.LayoutBase is not null && DerivesFrom(type, types.LayoutBase))
            {
                state.Layouts.Add(type);
            }
        }
    }

    private static void End(CompilationAnalysisContext context, KnownTypes types, State state)
    {
        var entryPoint = context.Compilation.GetEntryPoint(context.CancellationToken)?.Locations.FirstOrDefault(l => l.IsInSource);

        var missing = new List<string>();
        if (!state.AddCalled)
        {
            missing.Add("builder.AddDevityDefaults()");
        }

        if (!state.UseCalled)
        {
            missing.Add("app.UseDevityDefaults()");
        }

        if (missing.Count > 0)
        {
            context.ReportDiagnostic(Diagnostic.Create(MissingDefaults, entryPoint ?? Location.None, string.Join(" or ", missing)));
        }

        if (state.UseCalled && !state.HttpsRedirectionOff)
        {
            foreach (var location in state.OwnHttpsRedirections)
            {
                context.ReportDiagnostic(Diagnostic.Create(OwnHttpsRedirection, location));
            }
        }

        if (!types.Blazor)
        {
            return;
        }

        var near = state.AddLocation ?? entryPoint ?? Location.None;
        CheckPage(context, ErrorPage, state.ErrorPath, "error", state.Pages, near);
        CheckPage(context, NotFoundPage, state.NotFoundPath, "not-found", state.Pages, near);

        if (types.ReconnectModal is not null && !state.ReconnectModalUsed)
        {
            context.ReportDiagnostic(Diagnostic.Create(MissingReconnectModal, entryPoint ?? Location.None));
        }

        if (types.ErrorBoundary is null)
        {
            return;
        }

        foreach (var page in state.Pages)
        {
            if (page.OwnRenderMode && !state.TypesWithErrorBoundary.Contains(page.Type.OriginalDefinition)
                && !IsSuppressed(page.Type, InteractivePageWithoutBoundary.Id))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    InteractivePageWithoutBoundary, page.Location ?? page.Type.Locations.FirstOrDefault() ?? Location.None, page.Type.Name));
            }
        }

        foreach (var layout in state.Layouts)
        {
            var usedInteractively = state.LayoutsReferencedInCode.Contains(layout)
                || state.Pages.Any(p => !p.ExcludedFromInteractiveRouting && SymbolEqualityComparer.Default.Equals(p.Layout, layout));
            if (usedInteractively && !state.TypesWithErrorBoundary.Contains(layout) && !IsSuppressed(layout, MissingErrorBoundary.Id))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    MissingErrorBoundary, RazorFileLocation(layout, context.CancellationToken) ?? layout.Locations.FirstOrDefault() ?? Location.None, layout.Name));
            }
        }
    }

    private static void CheckPage(
        CompilationAnalysisContext context,
        DiagnosticDescriptor rule,
        PathSetting setting,
        string kind,
        IEnumerable<Page> pages,
        Location near)
    {
        if (!setting.Known || setting.Path is not { } path)
        {
            // Switched off (null), or set from something that is not a constant: nothing to check here.
            return;
        }

        var matches = pages.Where(p => p.Routes.Any(r => SamePath(r, path))).ToList();
        if (matches.Count == 0)
        {
            context.ReportDiagnostic(Diagnostic.Create(rule, near,
                $"No page has @page \"{path}\": add the app's {kind} page there, with @attribute [AllowAnonymous] and @attribute [ExcludeFromInteractiveRouting]"));
            return;
        }

        foreach (var page in matches)
        {
            var location = page.Location ?? page.Type.Locations.FirstOrDefault() ?? near;
            if (!page.AllowAnonymous)
            {
                context.ReportDiagnostic(Diagnostic.Create(rule, location,
                    $"The {kind} page {page.Type.Name} (\"{path}\") needs @attribute [AllowAnonymous]: without it, signed-out visitors are sent to the login page instead"));
            }

            if (!page.ExcludedFromInteractiveRouting)
            {
                context.ReportDiagnostic(Diagnostic.Create(rule, location,
                    $"The {kind} page {page.Type.Name} (\"{path}\") needs @attribute [ExcludeFromInteractiveRouting]: it must render without a live connection, which may be what failed"));
            }
        }
    }

    /// <summary>
    /// The .razor file a component was generated from, so the error points there rather than at a generated file in
    /// obj/. Razor's declaration file has no #line directives, but its render code maps every line back to the .razor
    /// file. A plain .cs component keeps its own location.
    /// </summary>
    internal static Location? RazorFileLocation(INamedTypeSymbol type, System.Threading.CancellationToken cancellationToken)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            foreach (var mapping in reference.SyntaxTree.GetLineMappings(cancellationToken))
            {
                var path = mapping.MappedSpan.Path;
                // A component is named after its file; _Imports.razor lines are mapped too.
                if (mapping.MappedSpan.IsValid
                    && string.Equals(System.IO.Path.GetFileName(path), type.Name + ".razor", StringComparison.OrdinalIgnoreCase))
                {
                    var start = new Microsoft.CodeAnalysis.Text.LinePosition(0, 0);
                    return Location.Create(path, default, new Microsoft.CodeAnalysis.Text.LinePositionSpan(start, start));
                }
            }
        }

        return null;
    }

    /// <summary>
    /// [SuppressMessage("Devity", "DEVITY005", Justification = "…")] on the component. The compiler only applies it to
    /// diagnostics inside the class, and these point at the .razor file instead.
    /// </summary>
    internal static bool IsSuppressed(INamedTypeSymbol type, string id) =>
        type.GetAttributes().Any(a =>
            a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.SuppressMessageAttribute"
            && a.ConstructorArguments.Length == 2
            && a.ConstructorArguments[1].Value is string checkId
            && (checkId == id || checkId.StartsWith(id + ":", StringComparison.Ordinal)));

    internal static bool SamePath(string template, string path) =>
        string.Equals(template.Trim('/'), path.Trim('/'), StringComparison.OrdinalIgnoreCase);

    internal static bool IsTrue(AnalyzerConfigOptions options, string key) =>
        options.TryGetValue(key, out var value) && string.Equals(value.Trim(), "true", StringComparison.OrdinalIgnoreCase);

    private static bool Is(INamedTypeSymbol? type, INamedTypeSymbol? expected) =>
        expected is not null && SymbolEqualityComparer.Default.Equals(type, expected);

    private static bool DerivesFrom(ITypeSymbol type, INamedTypeSymbol? baseType)
    {
        if (baseType is null)
        {
            return false;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, baseType))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class KnownTypes(Compilation compilation, bool blazor)
    {
        public bool Blazor { get; } = blazor;
        public INamedTypeSymbol? Options { get; } = compilation.GetTypeByMetadataName("Devity.Hosting.DevityDefaultsOptions");
        public INamedTypeSymbol? Route { get; } = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.RouteAttribute");
        public INamedTypeSymbol? Layout { get; } = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.LayoutAttribute");
        public INamedTypeSymbol? LayoutBase { get; } = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.LayoutComponentBase");
        public INamedTypeSymbol? AllowAnonymous { get; } = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute");
        public INamedTypeSymbol? ExcludeFromInteractiveRouting { get; } = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.ExcludeFromInteractiveRoutingAttribute");
        public INamedTypeSymbol? ReconnectModal { get; } = compilation.GetTypeByMetadataName("Devity.Blazor.DevityReconnectModal");
        public INamedTypeSymbol? ErrorBoundary { get; } = compilation.GetTypeByMetadataName("Devity.Blazor.DevityErrorBoundary");
        public INamedTypeSymbol? RenderModeAttribute { get; } = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.RenderModeAttribute");
    }

    private readonly struct PathSetting(bool known, string? path)
    {
        public static PathSetting Unknown => new(false, null);
        public bool Known { get; } = known;
        public string? Path { get; } = path;
    }

    private sealed class Page(INamedTypeSymbol type, List<string> routes, Location? location, INamedTypeSymbol? layout, bool allowAnonymous, bool excluded, bool ownRenderMode)
    {
        public INamedTypeSymbol Type { get; } = type;
        public Location? Location { get; } = location;
        public List<string> Routes { get; } = routes;
        public INamedTypeSymbol? Layout { get; } = layout;
        public bool AllowAnonymous { get; } = allowAnonymous;
        public bool ExcludedFromInteractiveRouting { get; } = excluded;
        public bool OwnRenderMode { get; } = ownRenderMode;
    }

    private sealed class State
    {
        public bool AddCalled;
        public bool UseCalled;
        public Location? AddLocation;
        public bool ReconnectModalUsed;
        public bool HttpsRedirectionOff;
        public readonly List<Location> OwnHttpsRedirections = [];
        public PathSetting ErrorPath = new(true, "/Error");
        public PathSetting NotFoundPath = new(true, "/not-found");
        public readonly List<Page> Pages = [];
        public readonly List<INamedTypeSymbol> Layouts = [];
        public readonly HashSet<ITypeSymbol> LayoutsReferencedInCode = new(SymbolEqualityComparer.Default);
        public readonly HashSet<ITypeSymbol> TypesWithErrorBoundary = new(SymbolEqualityComparer.Default);
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Devity.Analyzers;

/// <summary>
/// Keeps the account pages of the apps on Devity.Identity complete. The package has the behaviour and each app writes
/// the markup, so nothing but this check notices that an app has no page for something, or that its login page doesn't
/// offer passkeys. What is required is marked in the package, with AccountPageAttribute and AccountPartAttribute.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DevityAccountPagesAnalyzer : DiagnosticAnalyzer
{
    private const string HelpLink = "https://github.com/devitysw/Devity/blob/main/Devity.Identity/README.md#what-every-app-must-have";

    public static readonly DiagnosticDescriptor Page = new(
        "DEVITY009",
        "Every account page must be there",
        "{0}",
        DevityAppAnalyzer.Category, DiagnosticSeverity.Error, isEnabledByDefault: true, helpLinkUri: HelpLink,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor Part = new(
        "DEVITY010",
        "An account page must use every part it has",
        "{0} doesn't use {1}: its markup must have everything that {2} marks with [AccountPart]",
        DevityAppAnalyzer.Category, DiagnosticSeverity.Error, isEnabledByDefault: true, helpLinkUri: HelpLink,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Page, Part);

    public override void Initialize(AnalysisContext context)
    {
        // The components are code that Razor generates.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        var compilation = context.Compilation;
        if (!DevityAppAnalyzer.IsTrue(context.Options.AnalyzerConfigOptionsProvider.GlobalOptions, "build_property.DevityAppChecks")
            || compilation.GetTypeByMetadataName("Devity.Identity.AccountPageAttribute") is not { } pageAttribute
            || SymbolEqualityComparer.Default.Equals(pageAttribute.ContainingAssembly, compilation.Assembly)
            || compilation.GetTypeByMetadataName("Devity.Identity.AccountPartAttribute") is not { } partAttribute)
        {
            return;
        }

        var required = PagesOf(pageAttribute).ToList();
        var state = new State();

        context.RegisterOperationAction(c => OnProperty(c, state), OperationKind.PropertyReference);
        context.RegisterOperationAction(c => OnInvocation(c, state), OperationKind.Invocation);
        context.RegisterSymbolAction(c => OnType(c, state), SymbolKind.NamedType);
        context.RegisterCompilationEndAction(c => End(c, required, partAttribute, state));
    }

    private static IEnumerable<RequiredPage> PagesOf(INamedTypeSymbol pageAttribute)
    {
        var types = new Stack<INamespaceSymbol>(new[] { pageAttribute.ContainingAssembly.GlobalNamespace });
        while (types.Count > 0)
        {
            var current = types.Pop();
            foreach (var inner in current.GetNamespaceMembers())
            {
                types.Push(inner);
            }

            foreach (var type in current.GetTypeMembers())
            {
                if (Find(type, pageAttribute) is { } attribute && attribute.ConstructorArguments.FirstOrDefault().Value is string route)
                {
                    yield return new RequiredPage(type, route, FeatureOf(attribute), SkipOf(attribute));
                }
            }
        }
    }

    private static void OnProperty(OperationAnalysisContext context, State state)
    {
        for (var parent = context.Operation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is INameOfOperation)
            {
                return;
            }
        }

        if (context.ContainingSymbol.ContainingType is { } owner)
        {
            lock (state)
            {
                state.Usage(owner).Properties.Add(((IPropertyReferenceOperation)context.Operation).Property.OriginalDefinition);
            }
        }
    }

    private static void OnInvocation(OperationAnalysisContext context, State state)
    {
        // What Razor emits for <Component>: builder.OpenComponent<Component>(sequence).
        var method = ((IInvocationOperation)context.Operation).TargetMethod;
        if (method.Name == "OpenComponent" && method.TypeArguments.Length == 1
            && method.TypeArguments[0] is INamedTypeSymbol component && context.ContainingSymbol.ContainingType is { } owner)
        {
            lock (state)
            {
                state.Usage(owner).Types.Add(component.OriginalDefinition);
            }
        }
    }

    private static void OnType(SymbolAnalysisContext context, State state)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || type.IsAbstract)
        {
            return;
        }

        var routes = new List<string>();
        var excluded = false;
        foreach (var attribute in type.GetAttributes())
        {
            var name = attribute.AttributeClass?.ToDisplayString();
            if (name == "Microsoft.AspNetCore.Components.RouteAttribute" && attribute.ConstructorArguments.FirstOrDefault().Value is string route)
            {
                routes.Add(route);
            }
            else if (name == "Microsoft.AspNetCore.Components.ExcludeFromInteractiveRoutingAttribute")
            {
                excluded = true;
            }
        }

        lock (state)
        {
            state.Components.Add(new Component(type, routes, excluded));
        }
    }

    private static void End(CompilationAnalysisContext context, List<RequiredPage> pages, INamedTypeSymbol partAttribute, State state)
    {
        var without = new HashSet<int>(context.Compilation.Assembly.GetAttributes()
            .Where(a => a.AttributeClass?.ToDisplayString() == "Devity.Identity.WithoutAccountFeatureAttribute")
            .Select(a => a.ConstructorArguments.FirstOrDefault().Value).OfType<int>());
        var program = context.Compilation.GetEntryPoint(context.CancellationToken)?.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None;

        foreach (var page in pages)
        {
            var own = state.Components.Where(c => InheritsFrom(c.Type, page.Type) is not null).ToList();
            foreach (var component in own)
            {
                CheckComponent(context, page, component, partAttribute, without, state);
            }

            if (own.Count > 0 || without.Contains(page.Feature))
            {
                continue;
            }

            var instead = state.Components.Where(c => c.Routes.Any(r => DevityAppAnalyzer.SamePath(r, page.Route))).ToList();
            foreach (var component in instead)
            {
                Report(context, Page, component.Type, $"{component.Type.Name} (\"{page.Route}\") must have @inherits {Name(page.Type)}: without it, the page has its own copy of the behaviour");
            }

            if (instead.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(Page, program,
                    $"The app has no page \"{page.Route}\": add one with @inherits {Name(page.Type)}"
                    + (page.FeatureName is null ? "" : $", or [assembly: WithoutAccountFeature(AccountFeature.{page.FeatureName}, \"why\")] if the app doesn't have this")));
            }
        }
    }

    private static void CheckComponent(
        CompilationAnalysisContext context, RequiredPage page, Component component, INamedTypeSymbol partAttribute, HashSet<int> without, State state)
    {
        var type = component.Type;
        if (!component.Routes.Any(r => DevityAppAnalyzer.SamePath(r, page.Route)))
        {
            Report(context, Page, type, $"{type.Name} must have @page \"{page.Route}\": the other account pages and links in e-mails lead there");
        }

        if (!component.Excluded)
        {
            Report(context, Page, type, $"{type.Name} needs @attribute [ExcludeFromInteractiveRouting]: it reads and sets cookies, so it must render on the server for each request");
        }

        var used = state.PropertiesUsedBy(type);
        var missing = new List<string>();
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
            {
                if (Find(property, partAttribute) is not { } part || without.Contains(FeatureOf(part)) || page.Skip.Contains(property.Name))
                {
                    continue;
                }

                if (Argument(part, "Fields")?.Value is true)
                {
                    missing.AddRange(FieldsOf(property.Type)
                        .Where(input => !used.Contains(input.OriginalDefinition))
                        .Select(input => $"{property.Name}.{input.Name}")
                        .Where(name => !page.Skip.Contains(name)));
                }
                else if (!used.Contains(property.OriginalDefinition))
                {
                    missing.Add(property.Name);
                }
                else
                {
                    missing.AddRange(ItemOf(property.Type).GetMembers().OfType<IPropertySymbol>()
                        .Where(inner => Find(inner, partAttribute) is { } p && !without.Contains(FeatureOf(p)) && !used.Contains(inner.OriginalDefinition))
                        .Select(inner => $"{inner.Name} of {property.Name}"));
                }
            }
        }

        if (missing.Count > 0)
        {
            Report(context, Part, type, type.Name, string.Join(", ", missing), Name(page.Type));
        }
    }

    /// <summary>At the .razor file, and not at all when the component has [SuppressMessage] for the rule.</summary>
    private static void Report(CompilationAnalysisContext context, DiagnosticDescriptor rule, INamedTypeSymbol type, params object[] arguments)
    {
        if (!DevityAppAnalyzer.IsSuppressed(type, rule.Id))
        {
            var location = DevityAppAnalyzer.RazorFileLocation(type, context.CancellationToken) ?? type.Locations.FirstOrDefault() ?? Location.None;
            context.ReportDiagnostic(Diagnostic.Create(rule, location, arguments));
        }
    }

    /// <summary>The properties of a form's model that can be filled in, those of its base classes included.</summary>
    private static IEnumerable<IPropertySymbol> FieldsOf(ITypeSymbol model)
    {
        for (var current = model; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
            {
                if (!property.IsStatic && !property.IsOverride && property.SetMethod?.DeclaredAccessibility == Accessibility.Public)
                {
                    yield return property;
                }
            }
        }
    }

    /// <summary>The type of a list's items, else the type itself.</summary>
    private static ITypeSymbol ItemOf(ITypeSymbol type) =>
        type is INamedTypeSymbol { TypeArguments.Length: 1 } generic ? generic.TypeArguments[0] : type;

    private static INamedTypeSymbol? InheritsFrom(INamedTypeSymbol type, INamedTypeSymbol page)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, page))
            {
                return current;
            }
        }

        return null;
    }

    private static string Name(INamedTypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

    private static AttributeData? Find(ISymbol symbol, INamedTypeSymbol attribute) =>
        symbol.GetAttributes().FirstOrDefault(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attribute));

    private static TypedConstant? Argument(AttributeData attribute, string name)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name)
            {
                return argument.Value;
            }
        }

        return null;
    }

    /// <summary>AccountFeature as a number; None is 0, which no app can go without.</summary>
    private static int FeatureOf(AttributeData attribute) => Argument(attribute, "Feature")?.Value is int feature and not 0 ? feature : -1;

    private static string[] SkipOf(AttributeData attribute) =>
        Argument(attribute, "Skip") is { Kind: TypedConstantKind.Array } skip ? skip.Values.Select(v => v.Value).OfType<string>().ToArray() : [];

    private sealed class RequiredPage(INamedTypeSymbol type, string route, int feature, string[] skip)
    {
        public INamedTypeSymbol Type { get; } = type;
        public string Route { get; } = route;
        public int Feature { get; } = feature;
        public string[] Skip { get; } = skip;

        public string? FeatureName => Feature < 0 ? null
            : Type.ContainingAssembly.GetTypeByMetadataName("Devity.Identity.AccountFeature")?.GetMembers().OfType<IFieldSymbol>()
                .FirstOrDefault(member => member.ConstantValue is int value && value == Feature)?.Name;
    }

    private sealed class Component(INamedTypeSymbol type, List<string> routes, bool excluded)
    {
        public INamedTypeSymbol Type { get; } = type;
        public List<string> Routes { get; } = routes;
        public bool Excluded { get; } = excluded;
    }

    private sealed class Usage
    {
        public readonly HashSet<ISymbol> Properties = new(SymbolEqualityComparer.Default);
        public readonly HashSet<ISymbol> Types = new(SymbolEqualityComparer.Default);
    }

    private sealed class State
    {
        private readonly Dictionary<ISymbol, Usage> _usages = new(SymbolEqualityComparer.Default);

        public readonly List<Component> Components = [];

        public Usage Usage(INamedTypeSymbol type)
        {
            if (!_usages.TryGetValue(type.OriginalDefinition, out var usage))
            {
                _usages[type.OriginalDefinition] = usage = new Usage();
            }

            return usage;
        }

        /// <summary>By the page, its base classes in the app, and the app's components in its markup, however deep.</summary>
        public HashSet<ISymbol> PropertiesUsedBy(INamedTypeSymbol page)
        {
            var used = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            var seen = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            var types = new Stack<ISymbol>(new[] { page });
            while (types.Count > 0)
            {
                var type = types.Pop();
                if (!seen.Add(type))
                {
                    continue;
                }

                if (((INamedTypeSymbol)type).BaseType is { } parent)
                {
                    types.Push(parent.OriginalDefinition);
                }

                if (_usages.TryGetValue(type, out var usage))
                {
                    used.UnionWith(usage.Properties);
                    foreach (var component in usage.Types)
                    {
                        types.Push(component);
                    }
                }
            }

            return used;
        }
    }
}

using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Aioros.ReactiveUI.Generators.Navigation;

/// <summary>
/// Reports, at build time, a <c>RoutingState</c> navigation to a view model whose type no <c>ReactiveRoutes.Map</c> of the
/// project maps: it stays on its router, which a <c>RoutedViewHost</c> shows, so no address holds it and the web shows it
/// only in the answer to the post that navigated. A project that maps no view model routes none, and is not reported.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnmappedNavigationAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Unmapped = new(
        "AIOROSRX002",
        "A navigation goes to a view model no route maps",
        "'{0}' has no route, so no address shows it: it stays on the router, and the web shows it only in the answer to the post that navigated (a reload or a link loses it); map it to a page with Map<{0}>(path) in AddReactiveRoutes",
        "Aioros.ReactiveUI",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Unmapped];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        var seen = new Navigations();
        context.RegisterOperationAction(operation => seen.Read((IInvocationOperation)operation.Operation), OperationKind.Invocation);
        context.RegisterCompilationEndAction(end =>
        {
            foreach (var (type, location) in seen.Unaddressed())
            {
                end.ReportDiagnostic(Diagnostic.Create(Unmapped, location, type.Name));
            }
        });
    }

    private sealed class Navigations
    {
        private ImmutableHashSet<ITypeSymbol> _mapped = ImmutableHashSet.Create<ITypeSymbol>(SymbolEqualityComparer.Default);
        private ImmutableList<(ITypeSymbol Type, Location Location)> _targets = [];

        public void Read(IInvocationOperation invocation)
        {
            var method = invocation.TargetMethod;
            if (method is { Name: "Map", TypeArguments.Length: 1 } && method.ContainingType is { Name: "ReactiveRoutes" } routes && routes.ContainingNamespace.ToDisplayString() == "Aioros.ReactiveUI.Navigation")
            {
                ImmutableInterlocked.Update(ref _mapped, static (mapped, type) => mapped.Add(type), method.TypeArguments[0]);
            }
            else if (method.Name == "Execute"
                && invocation.Instance is IPropertyReferenceOperation { Property: { Name: "Navigate" or "NavigateAndReset" } property }
                && IsReactive(property.ContainingType, "RoutingState")
                && invocation.Arguments.Length == 1
                && Unwrapped(invocation.Arguments[0].Value) is IObjectCreationOperation { Type: { } created } creation)
            {
                ImmutableInterlocked.Update(ref _targets, static (targets, target) => targets.Add(target), (created, creation.Syntax.GetLocation()));
            }
        }

        public ImmutableArray<(ITypeSymbol Type, Location Location)> Unaddressed()
        {
            var mapped = Volatile.Read(ref _mapped);
            return mapped.IsEmpty ? [] : [.. Volatile.Read(ref _targets).Where(target => !mapped.Contains(target.Type))];
        }

        private static bool IsReactive(ISymbol symbol, string name) =>
            symbol.Name == name && symbol.ContainingNamespace.ToDisplayString().StartsWith("ReactiveUI", System.StringComparison.Ordinal);

        private static IOperation Unwrapped(IOperation value) => value is IConversionOperation conversion ? Unwrapped(conversion.Operand) : value;
    }
}

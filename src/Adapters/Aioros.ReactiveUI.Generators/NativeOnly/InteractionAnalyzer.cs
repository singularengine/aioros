using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Aioros.ReactiveUI.Generators.NativeOnly;

/// <summary>
/// Reports, at build time, an <c>Interaction&lt;TInput, TOutput&gt;</c> of a view model whose handler nothing in the app
/// registers: a view of another assembly (a native-only project) would be the only one to answer it, and on the web
/// nothing would. A handler the class or any code of the project registers (a page's code-behind, which runs on the web
/// too) answers it everywhere.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InteractionAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor NativeOnly = new(
        "AIOROSRX001",
        "No code of the app handles an interaction",
        "'{0}' of '{1}' is an Interaction no code of this project handles: only a view of another project would answer it, and on the web nothing does, so register its handler in the view model or in the page's code-behind",
        "Aioros.ReactiveUI",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [NativeOnly];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        var handled = new HandledMembers();
        context.RegisterSymbolAction(symbol => handled.Declare((INamedTypeSymbol)symbol.Symbol), SymbolKind.NamedType);
        context.RegisterOperationAction(operation => handled.Read((IInvocationOperation)operation.Operation), OperationKind.Invocation);
        context.RegisterCompilationEndAction(end =>
        {
            foreach (var member in handled.Unhandled())
            {
                end.ReportDiagnostic(Diagnostic.Create(NativeOnly, member.Locations.FirstOrDefault(), member.Name, member.ContainingType.Name));
            }
        });
    }

    private sealed class HandledMembers
    {
        private ImmutableHashSet<ISymbol> _members = ImmutableHashSet.Create<ISymbol>(SymbolEqualityComparer.Default);
        private ImmutableList<ISymbol> _interactions = [];

        public void Declare(INamedTypeSymbol type)
        {
            var interactions = type.GetMembers().Where(member => !member.IsImplicitlyDeclared && member.DeclaredAccessibility != Accessibility.Private && IsInteraction(ValueType(member))).ToImmutableArray();
            if (!interactions.IsEmpty)
            {
                ImmutableInterlocked.Update(ref _interactions, static (all, found) => all.AddRange(found), interactions);
            }
        }

        public ImmutableArray<ISymbol> Unhandled()
        {
            var members = Volatile.Read(ref _members);
            return [.. Volatile.Read(ref _interactions).Where(member => !members.Contains(member))];
        }

        public void Read(IInvocationOperation invocation)
        {
            if (invocation.TargetMethod.Name == "RegisterHandler" && invocation.Instance is IMemberReferenceOperation { Member: { } member })
            {
                ImmutableInterlocked.Update(ref _members, static (members, member) => members.Add(member), member.OriginalDefinition);
            }
        }

        private static ITypeSymbol? ValueType(ISymbol member) => member switch
        {
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            _ => null,
        };

        private static bool IsInteraction(ITypeSymbol? type) =>
            type is INamedTypeSymbol named && new[] { named }.Concat(named.AllInterfaces).Any(candidate =>
                candidate.MetadataName == "IInteraction`2" && candidate.ContainingNamespace.ToDisplayString().StartsWith("ReactiveUI", System.StringComparison.Ordinal));
    }
}

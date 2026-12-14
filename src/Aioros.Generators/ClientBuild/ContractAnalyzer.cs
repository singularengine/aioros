using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Aioros.Generators.ClientBuild;

/// <summary>
/// Reports a server function whose contract would not reach the installed client: its interface declared in server
/// code, a type it takes or returns that is server-only, or an entity a server <c>DbContext</c> maps. Every <c>/_sf</c>
/// call crosses the network, so its contract must exist on both sides. With a reference marked
/// <c>Aioros="Contract"</c>, every server function's interface lives there.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ContractAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor ServerOnlyContract = new(
        "AIOROS052",
        "A server function's contract is not client code",
        "{0}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor OutsideContractProject = new(
        "AIOROS053",
        "A server function's interface is outside the contract project",
        "'{0}' is a server function's interface outside the contract project; the app marks {1} Aioros=\"Contract\", which then holds every server function's interface, so move it there",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private const string Attribute = "Aioros.Functions.ServerFunctionsAttribute";
    private const string Registration = "Microsoft.AspNetCore.Builder.AiorosFunctionRegistration";
    private const string Remedy = "everything a server function takes or returns reaches the installed client, so use a contract type: a DTO in client code or in a project marked Aioros=\"Contract\"";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(ServerOnlyContract, OutsideContractProject);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext start)
    {
        if (start.Compilation.GetTypeByMetadataName(Attribute) is not { } attribute)
        {
            return;
        }

        var boundary = ServerBoundary.Read(start.Compilation, start.Options, start.CancellationToken);
        var contracts = string.Join(", ", boundary.Closure.Contracts.OrderBy(name => name, StringComparer.Ordinal));
        if (!boundary.Active && contracts.Length == 0)
        {
            return;
        }

        var rules = new Rules(boundary, boundary.Active ? boundary.Entities(start.Compilation, start.CancellationToken) : ImmutableDictionary<ITypeSymbol, string>.Empty, contracts, BoundaryAnalyzer.Severity(start.Options));
        start.RegisterSymbolAction(symbol =>
        {
            if (symbol.Symbol is INamedTypeSymbol { TypeKind: TypeKind.Interface } service && Marked(service, attribute))
            {
                rules.Check(service, service.Locations.FirstOrDefault() ?? Location.None, symbol.ReportDiagnostic);
            }
        }, SymbolKind.NamedType);
        start.RegisterOperationAction(operation => Registered(operation, attribute, rules), OperationKind.Invocation);
    }

    private static void Registered(OperationAnalysisContext operation, INamedTypeSymbol attribute, Rules rules)
    {
        var invocation = (IInvocationOperation)operation.Operation;
        var method = invocation.TargetMethod.ReducedFrom ?? invocation.TargetMethod;
        if (method is { Name: "AddServerFunction", TypeArguments.Length: 2 }
            && method.ContainingType?.ToDisplayString() == Registration
            && invocation.TargetMethod.TypeArguments[0] is INamedTypeSymbol service
            && !(Marked(service, attribute) && SymbolEqualityComparer.Default.Equals(service.ContainingAssembly, operation.Compilation.Assembly)))
        {
            rules.Check(service, invocation.Syntax.GetLocation(), operation.ReportDiagnostic);
        }
    }

    /// <summary>Whether <paramref name="name"/> is part of the declaration of a server function's interface marked <c>[ServerFunctions]</c>, which this analyzer reports on its own.</summary>
    internal static bool InContract(SyntaxNode name, SemanticModel model, CancellationToken cancellationToken) =>
        name.Ancestors().OfType<InterfaceDeclarationSyntax>().FirstOrDefault() is { } declaration
        && model.GetDeclaredSymbol(declaration, cancellationToken) is { } service
        && service.GetAttributes().Any(candidate => candidate.AttributeClass?.ToDisplayString() == Attribute);

    private static bool Marked(INamedTypeSymbol service, INamedTypeSymbol attribute) =>
        service.GetAttributes().Any(candidate => SymbolEqualityComparer.Default.Equals(candidate.AttributeClass, attribute));

    private sealed class Rules(ServerBoundary boundary, ImmutableDictionary<ITypeSymbol, string> entities, string contracts, DiagnosticSeverity severity)
    {
        public void Check(INamedTypeSymbol service, Location location, Action<Diagnostic> report)
        {
            if (contracts.Length > 0 && !boundary.Closure.Contracts.Contains(service.ContainingAssembly.Identity.Name))
            {
                report(Diagnostic.Create(OutsideContractProject, location, service.Name, contracts));
            }

            if (boundary.Find(service) is { } own)
            {
                report(Diagnostic.Create(ServerOnlyContract, location, severity, null, null,
                    $"'{service.Name}' is a server function's interface, but it is {own.Why}; the installed client calls it, so declare it in client code"));
                return;
            }

            foreach (var method in service.GetMembers().OfType<IMethodSymbol>().Where(method => method.MethodKind == MethodKind.Ordinary))
            {
                var at = method.Locations.FirstOrDefault() is { IsInSource: true } declared ? declared : location;
                var name = service.Name + "." + method.Name;
                foreach (var (verb, type) in method.Parameters.Select(parameter => ("takes", parameter.Type)).Prepend(("returns", method.ReturnType)))
                {
                    if (boundary.Find(type) is { } found)
                    {
                        report(Diagnostic.Create(ServerOnlyContract, at, severity, null, null, $"'{name}' {verb} '{found.Name}', which is server-only ({found.Why}); {Remedy}"));
                    }
                    else if (boundary.Library(type) is { } library)
                    {
                        report(Diagnostic.Create(ServerOnlyContract, at, severity, null, null, $"'{name}' {verb} '{library.Name}', which is server-only (from {library.Library}, a server-only library); {Remedy}"));
                    }
                    else if (Entity(type, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default)) is { } entity)
                    {
                        var holder = entity.Holder is null ? $"'{entity.Type.Name}', an entity" : $"'{entity.Holder}', which holds '{entity.Type.Name}', an entity";
                        report(Diagnostic.Create(ServerOnlyContract, at, severity, null, null,
                            $"'{name}' {verb} {holder} that '{entity.Context}' maps (DbSet<{entity.Type.Name}>); a server function sends all of it to the installed client, so return a DTO with only what the client needs"));
                    }
                }
            }
        }

        private (ITypeSymbol Type, string Context, string? Holder)? Entity(ITypeSymbol type, HashSet<ITypeSymbol> seen)
        {
            if (entities.IsEmpty || !seen.Add(type))
            {
                return null;
            }

            if (entities.TryGetValue(type, out var context))
            {
                return (type, context, null);
            }

            var parts = type switch
            {
                IArrayTypeSymbol array => [array.ElementType],
                INamedTypeSymbol named when named.TypeArguments.Length > 0 => named.TypeArguments.ToList(),
                _ => new List<ITypeSymbol>(),
            };
            if (type is INamedTypeSymbol owned && Owned(owned))
            {
                parts.AddRange(owned.GetMembers().OfType<IPropertySymbol>().Where(property => !property.IsStatic && property.DeclaredAccessibility == Accessibility.Public).Select(property => property.Type));
            }

            foreach (var part in parts)
            {
                if (Entity(part, seen) is { } found)
                {
                    return (found.Type, found.Context, found.Holder ?? (type is INamedTypeSymbol holder && Owned(holder) ? holder.Name : null));
                }
            }

            return null;
        }

        private static bool Owned(INamedTypeSymbol type) =>
            type is { IsTupleType: false, SpecialType: SpecialType.None }
            && type.ContainingNamespace?.ToDisplayString().Split('.')[0] is not ("System" or "Microsoft");
    }
}

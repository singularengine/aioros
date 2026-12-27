using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// The types whose instances the app's static members hold (a record of translations a static field keeps, a shared
/// default): an instance of one at a model's place may be every request's, so a snapshot never writes into it nor into
/// anything it holds.
/// </summary>
internal static class SharedTypes
{
    /// <summary>The names, as the generated code writes them, of the types held by the static fields and auto-properties the assemblies' sources declare.</summary>
    public static HashSet<string> Of(IEnumerable<IAssemblySymbol> assemblies)
    {
        var shared = new HashSet<string>(System.StringComparer.Ordinal);
        foreach (var type in assemblies.SelectMany(static assembly => Types(assembly.GlobalNamespace)))
        {
            foreach (var member in type.GetMembers().Where(static member => member.IsStatic))
            {
                var held = member switch
                {
                    IFieldSymbol { IsConst: false, IsImplicitlyDeclared: false } field => field.Type,
                    IPropertySymbol property when Auto(property) => property.Type,
                    _ => null,
                };
                Add(shared, held);
            }
        }

        return shared;
    }

    private static void Add(HashSet<string> shared, ITypeSymbol? type)
    {
        if (type is IArrayTypeSymbol array)
        {
            Add(shared, array.ElementType);
        }
        else if (type is INamedTypeSymbol named)
        {
            if (named.DeclaringSyntaxReferences.Length > 0)
            {
                shared.Add(GraphTypes.Name(named));
            }

            foreach (var argument in named.TypeArguments)
            {
                Add(shared, argument);
            }
        }
    }

    private static bool Auto(IPropertySymbol property) =>
        property.DeclaringSyntaxReferences.Select(static reference => reference.GetSyntax()).OfType<PropertyDeclarationSyntax>()
            .Any(static declaration => declaration.ExpressionBody is null && declaration.AccessorList?.Accessors.All(static accessor => accessor.Body is null && accessor.ExpressionBody is null) == true);

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceOrTypeSymbol container)
    {
        foreach (var member in container.GetMembers())
        {
            if (member is INamespaceOrTypeSymbol inner && (member is INamespaceSymbol || inner.Locations.Any(static location => location.IsInSource)))
            {
                if (inner is INamedTypeSymbol type)
                {
                    yield return type;
                }

                foreach (var nested in Types(inner))
                {
                    yield return nested;
                }
            }
        }
    }
}

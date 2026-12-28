using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>A library's types as its assembly's metadata declares them, and the data classes the graph builds again by their public properties.</summary>
internal sealed class LibraryTypes(Compilation compilation)
{
    private Compilation? _imported;

    /// <summary>
    /// The library's type as its assembly's metadata declares it, private members included (a reference compiled as an
    /// implementation, as a NuGet package's <c>lib</c> folder holds it), or nothing when the build cannot read it.
    /// </summary>
    public INamedTypeSymbol? Imported(INamedTypeSymbol type)
    {
        _imported ??= compilation.WithOptions(compilation.Options.WithMetadataImportOptions(MetadataImportOptions.All));
        return Find(_imported, type.OriginalDefinition);
    }

    /// <summary>A type of the metadata <see cref="Imported"/> reads, as the app's compilation names it, or nothing for one the app cannot name.</summary>
    public ITypeSymbol? Mapped(ITypeSymbol type)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                return Mapped(array.ElementType) is { } element ? compilation.CreateArrayTypeSymbol(element, array.Rank) : null;
            case INamedTypeSymbol { IsGenericType: false, SpecialType: not SpecialType.None } special:
                return compilation.GetSpecialType(special.SpecialType);
            case INamedTypeSymbol named when Find(compilation, named.OriginalDefinition) is { } found:
                if (!named.IsGenericType)
                {
                    return found;
                }

                var arguments = named.TypeArguments.Select(Mapped).ToList();
                return arguments.TrueForAll(static argument => argument is not null) ? found.Construct([.. arguments!]) : null;
            default:
                return null;
        }
    }

    private static INamedTypeSymbol? Find(Compilation within, INamedTypeSymbol type) =>
        type.ContainingAssembly is { } assembly
            ? within.GetTypesByMetadataName(ViewModelGraph.Metadata(type)).FirstOrDefault(found => found.ContainingAssembly?.Identity.Equals(assembly.Identity) == true)
            : null;

    /// <summary>A library data class's parts, its chosen constructor's first, and how many that constructor takes.</summary>
    public static (List<IPropertySymbol> Parts, int Constructed)? Members(INamedTypeSymbol named)
    {
        var properties = Chain(named).SelectMany(static type => type.GetMembers().OfType<IPropertySymbol>())
            .Where(static property => property is { IsStatic: false, IsIndexer: false, DeclaredAccessibility: Accessibility.Public, GetMethod.DeclaredAccessibility: Accessibility.Public })
            .GroupBy(static property => property.Name, StringComparer.Ordinal).Select(static group => group.First()).ToList();
        var constructor = named.InstanceConstructors.Where(static constructor => constructor.DeclaredAccessibility == Accessibility.Public)
            .Select(constructor => (constructor, Taken: constructor.Parameters.Select(parameter => properties.Find(property => string.Equals(property.Name, parameter.Name, StringComparison.OrdinalIgnoreCase)
                && SymbolEqualityComparer.Default.Equals(property.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated), parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)))).ToList()))
            .Where(static candidate => candidate.Taken.TrueForAll(static property => property is not null))
            .OrderByDescending(static candidate => candidate.Taken.Count).FirstOrDefault();
        if (constructor.constructor is null)
        {
            return null;
        }

        var taken = constructor.Taken.OfType<IPropertySymbol>().ToList();
        var set = properties.Where(property => !taken.Contains(property, SymbolEqualityComparer.Default) && property.SetMethod is { IsInitOnly: false, DeclaredAccessibility: Accessibility.Public });
        return ([.. taken, .. set], taken.Count);
    }

    public static bool Plain(INamedTypeSymbol named) =>
        !Chain(named).SelectMany(static type => type.GetMembers().OfType<IMethodSymbol>())
            .Any(static method => method is { IsStatic: false, MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Public } && method.Name is not ("Equals" or "GetHashCode" or "ToString" or "Deconstruct"));

    private static IEnumerable<INamedTypeSymbol> Chain(INamedTypeSymbol type)
    {
        for (var current = type; current is { SpecialType: SpecialType.None }; current = current.BaseType)
        {
            yield return current;
        }
    }
}

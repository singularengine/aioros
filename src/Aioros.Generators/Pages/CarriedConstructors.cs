using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// The public constructor a class with no public parameterless one is built again through (GENERATOR-691): its primary
/// constructor, else another, whose every parameter is read back from the instance, as a parameter the primary
/// constructor's members read, which the compiler keeps in a field of its own (<c>&lt;name&gt;P</c>), or as the public
/// property of the parameter's name and type, as a positional record's are; nothing when none is.
/// </summary>
internal static class CarriedConstructors
{
    public static IReadOnlyList<CarriedArgument>? Of(INamedTypeSymbol type, Compilation compilation)
    {
        if (type.IsAbstract || type.IsGenericType)
        {
            return null;
        }

        var primary = Primary(type);
        foreach (var constructor in type.InstanceConstructors.Where(static constructor => constructor.DeclaredAccessibility == Accessibility.Public && constructor.Parameters.Length > 0)
            .OrderBy(constructor => SymbolEqualityComparer.Default.Equals(constructor, primary?.Constructor) ? 0 : 1))
        {
            var primaryOne = SymbolEqualityComparer.Default.Equals(constructor, primary?.Constructor);
            var arguments = constructor.Parameters.Select(parameter => Argument(type, parameter, primaryOne ? primary : null, compilation)).ToList();
            if (arguments.TrueForAll(static argument => argument is not null))
            {
                return [.. arguments.Select(static argument => argument!)];
            }
        }

        return null;
    }

    private static CarriedArgument? Argument(INamedTypeSymbol type, IParameterSymbol parameter, (IMethodSymbol Constructor, TypeDeclarationSyntax Declaration)? primary, Compilation compilation)
    {
        if (primary is { } declared && Captured(declared.Declaration, parameter, compilation))
        {
            return new CarriedArgument(parameter.Type, "<" + parameter.Name + ">P", null);
        }

        var property = type.GetMembers().OfType<IPropertySymbol>().Where(property => !property.IsStatic && property.DeclaredAccessibility == Accessibility.Public && property.GetMethod is not null && !property.IsIndexer
                && SymbolEqualityComparer.Default.Equals(property.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated), parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)))
            .OrderBy(property => property.Name == parameter.Name ? 0 : 1)
            .FirstOrDefault(property => string.Equals(property.Name, parameter.Name, StringComparison.OrdinalIgnoreCase));
        return property is null ? null : new CarriedArgument(parameter.Type, null, property.Name);
    }

    private static (IMethodSymbol Constructor, TypeDeclarationSyntax Declaration)? Primary(INamedTypeSymbol type)
    {
        foreach (var declaration in type.DeclaringSyntaxReferences.Select(static reference => reference.GetSyntax()).OfType<TypeDeclarationSyntax>().Where(static declaration => declaration.ParameterList is not null))
        {
            var constructor = type.InstanceConstructors.FirstOrDefault(constructor => constructor.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() == declaration));
            if (constructor is not null)
            {
                return (constructor, declaration);
            }
        }

        return null;
    }

    /// <summary>Whether a member of the type reads the primary constructor's parameter outside the initializers, so the compiler keeps it in a field.</summary>
    private static bool Captured(TypeDeclarationSyntax declaration, IParameterSymbol parameter, Compilation compilation)
    {
        if (!compilation.SyntaxTrees.Contains(declaration.SyntaxTree))
        {
            return false;
        }

        var semantic = compilation.GetSemanticModel(declaration.SyntaxTree);
        return declaration.Members.Where(static member => member is not FieldDeclarationSyntax and not BaseTypeDeclarationSyntax)
            .SelectMany(static member => member is PropertyDeclarationSyntax { Initializer: { } initializer } property ? property.DescendantNodes(node => node != initializer) : member.DescendantNodes())
            .OfType<IdentifierNameSyntax>()
            .Any(name => name.Identifier.ValueText == parameter.Name && SymbolEqualityComparer.Default.Equals(semantic.GetSymbolInfo(name).Symbol, parameter));
    }
}

/// <summary>A constructor's parameter as the instance gives it back: its type, and the compiler's field that keeps it or the property of its name.</summary>
internal sealed class CarriedArgument(ITypeSymbol type, string? field, string? property)
{
    public ITypeSymbol Type { get; } = type;

    public string? Field { get; } = field;

    public string? Property { get; } = property;
}

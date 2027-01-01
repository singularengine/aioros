using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Aioros.Generators.Pages;

/// <summary>What the view-only proof (<see cref="ViewCommands"/>) reads of the app's symbols: members along a type's chain, the members CommunityToolkit generates, and the values a delegate or conversion wraps.</summary>
internal static class ViewSymbols
{
    private const string RelayCommandAttribute = "CommunityToolkit.Mvvm.Input.RelayCommandAttribute";

    private const string ObservableProperty = "CommunityToolkit.Mvvm.ComponentModel.ObservablePropertyAttribute";

    public static IEnumerable<ISymbol> Members(ITypeSymbol type) => Chain(type).SelectMany(current => current.GetMembers());

    public static IEnumerable<INamedTypeSymbol> Chain(ITypeSymbol type)
    {
        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    public static bool InApp(ISymbol symbol) => symbol.ContainingAssembly is ISourceAssemblySymbol;

    public static Dictionary<int, ViewBound> Arguments(IMethodSymbol method, bool owned) =>
        method.Parameters.ToDictionary(parameter => parameter.Ordinal, _ => new ViewBound(owned, null, null));

    public static bool Plain(IMethodSymbol method) => method.ReturnsVoid && !method.IsAsync && method.Parameters.All(parameter => parameter.RefKind == RefKind.None);

    /// <summary>
    /// An accessor without a body of its own: an auto property's, or a partial property's CommunityToolkit implements
    /// (<c>[ObservableProperty]</c>); a partial property another generator implements runs code the proof cannot read.
    /// </summary>
    public static bool Accessor(IMethodSymbol method) =>
        method.MethodKind is MethodKind.PropertyGet or MethodKind.PropertySet
        && !method.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() is AccessorDeclarationSyntax { Body: not null } or AccessorDeclarationSyntax { ExpressionBody: not null } or ArrowExpressionClauseSyntax)
        && (method.AssociatedSymbol is not IPropertySymbol { IsPartialDefinition: true, PartialImplementationPart: null } partial
            || partial.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == ObservableProperty));

    /// <summary>
    /// Whether a partial method the app declares without an implementation may have none, so the compiler drops its calls:
    /// one with no access modifier, returning nothing and without <c>out</c> parameters (C# 3's partial methods). Any other
    /// must be implemented, so one the proof sees no implementation of is another generator's, whose code it cannot read.
    /// </summary>
    public static bool Unimplemented(IMethodSymbol method) =>
        method.IsPartialDefinition && method.PartialImplementationPart is null && method.ReturnsVoid && !method.IsVirtual && !method.IsOverride && !method.IsExtern
        && method.Parameters.All(parameter => parameter.RefKind != RefKind.Out)
        && method.DeclaringSyntaxReferences.All(reference => reference.GetSyntax() is MethodDeclarationSyntax declaration
            && !declaration.Modifiers.Any(modifier => modifier.Kind() is SyntaxKind.PublicKeyword or SyntaxKind.PrivateKeyword or SyntaxKind.ProtectedKeyword or SyntaxKind.InternalKeyword));

    /// <summary>The <c>[RelayCommand]</c> method CommunityToolkit turns into this command property: <c>Save</c> or <c>SaveAsync</c> for <c>SaveCommand</c>.</summary>
    public static IMethodSymbol? Generated(ITypeSymbol type, string name) =>
        name.EndsWith("Command", StringComparison.Ordinal) && name.Substring(0, name.Length - "Command".Length) is var method
            ? Members(type).OfType<IMethodSymbol>().FirstOrDefault(candidate => (candidate.Name == method || candidate.Name == method + "Async")
                && candidate.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == RelayCommandAttribute))
            : null;

    /// <summary>The <c>[ObservableProperty]</c> field CommunityToolkit turns into this property.</summary>
    public static IFieldSymbol? ObservedField(ITypeSymbol type, string name) =>
        Members(type).OfType<IFieldSymbol>().FirstOrDefault(field => Property(field) == name && field.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == ObservableProperty));

    public static bool GeneratedName(ITypeSymbol type, string name) => ObservedField(type, name) is not null || Generated(type, name) is not null;

    private static string Property(IFieldSymbol field)
    {
        var name = field.Name.StartsWith("m_", StringComparison.Ordinal) ? field.Name.Substring(2) : field.Name.TrimStart('_');
        return name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name.Substring(1);
    }

    public static string Name(ExpressionSyntax expression) => expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => string.Empty,
    };

    public static bool IsDelegate(IOperation? operation) => operation is IAnonymousFunctionOperation or IMethodReferenceOperation;

    public static IOperation? Unwrapped(IOperation? operation)
    {
        while (true)
        {
            switch (operation)
            {
                case IConversionOperation conversion:
                    operation = conversion.Operand;
                    continue;
                case IDelegateCreationOperation creation:
                    operation = creation.Target;
                    continue;
                case IParenthesizedOperation parenthesized:
                    operation = parenthesized.Operand;
                    continue;
                default:
                    return operation;
            }
        }
    }
}

/// <summary>What a parameter of the code being read was given at its call: whether the visitor owns the value, and the delegate it is when one was passed, with the scope that created it.</summary>
internal sealed class ViewBound(bool owned, IOperation? given, ViewScope? home)
{
    public bool Owned { get; } = owned;

    public IOperation? Given { get; } = given;

    public ViewScope? Home { get; } = home;
}

/// <summary>
/// Where code is read: whether the object it runs on is the visitor's own (<c>this</c>), the type whose code it is, what
/// its parameters were given, its body (where its locals are assigned) and the scope a lambda was created in.
/// </summary>
internal sealed class ViewScope
{
    public bool This { get; set; }

    public INamedTypeSymbol? Type { get; set; }

    public Dictionary<int, ViewBound> Parameters { get; set; } = [];

    public ISymbol? Owner { get; set; }

    public IOperation? Body { get; set; }

    public ViewScope? Outer { get; set; }

    public int Depth { get; set; }

    public static ViewScope Root(INamedTypeSymbol type) => new() { This = true, Type = type };

    public ViewBound? Parameter(IParameterSymbol parameter)
    {
        for (var scope = this; scope is not null; scope = scope.Outer)
        {
            if (SymbolEqualityComparer.Default.Equals(scope.Owner, parameter.ContainingSymbol?.OriginalDefinition) && scope.Parameters.TryGetValue(parameter.Ordinal, out var bound))
            {
                return bound;
            }
        }

        return null;
    }
}

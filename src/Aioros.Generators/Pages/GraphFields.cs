using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// The instance fields an object of the graph is read and written through, as the runtime lays them out: the fields its
/// own types declare, base types first, with the backing fields of auto-properties and of a toolkit's partial
/// properties and the fields a primary constructor's captured parameters live in (<c>&lt;name&gt;P</c>), which are given. A field is reached with an
/// <c>[UnsafeAccessor]</c>, so a private or a read-only one is written as any other; an object is created with its
/// parameterless constructor, of any accessibility, or uninitialized when it has none.
/// </summary>
internal static class GraphFields
{
    private const string Observable = "CommunityToolkit.Mvvm.ComponentModel.ObservablePropertyAttribute";

    /// <summary>
    /// The fields of an object of <paramref name="type"/>, in order. A field is given when the type's code only assigns it
    /// what it was handed, of a type the container or a loader hands the pages' models (<paramref name="service"/>), or an
    /// object a static member holds; it is marked so unless <paramref name="kept"/> names it.
    /// </summary>
    public static List<GraphField> Of(ViewModelGraph graph, INamedTypeSymbol type, Func<INamedTypeSymbol, string, bool> kept, Func<ITypeSymbol, bool> service)
    {
        var chain = new List<INamedTypeSymbol>();
        for (var current = type; current is not null && current.SpecialType == SpecialType.None && !Drawing(current); current = current.BaseType)
        {
            chain.Insert(0, current);
        }

        var fields = new List<GraphField>();
        foreach (var declaring in chain.Where(static declaring => !declaring.IsGenericType))
        {
            if (graph.Own(declaring))
            {
                Declared(graph, declaring, (kept, service), fields);
            }
            else
            {
                Inherited(graph, declaring, fields);
            }
        }

        return fields;
    }

    private static string Stem(string field)
    {
        if (field.StartsWith("<", StringComparison.Ordinal) && field.IndexOf(">k__BackingField", StringComparison.Ordinal) is var end and > 1)
        {
            return field.Substring(1, end - 1);
        }

        var name = field.TrimStart('_');
        return name.StartsWith("m_", StringComparison.Ordinal) ? name.Substring(2) : name;
    }

    private static bool Drawing(INamedTypeSymbol type) =>
        type.ContainingNamespace?.ToDisplayString() is { } space && (space == "Avalonia" || space.StartsWith("Avalonia.", StringComparison.Ordinal));

    /// <summary>
    /// The fields a library's base class declares, read from its assembly's metadata, private ones included: its state is
    /// the model's as much as the app's own fields are (<c>ObservableValidator</c>'s error store and count). A field is
    /// restored through the property the library names after it when that property can be set, since only the library
    /// knows what its setter does (<c>ObservableRecipient.IsActive</c> registers the recipient's messages), and written into
    /// its storage otherwise; a field of a type the app cannot name is the model built anew's.
    /// </summary>
    private static void Inherited(ViewModelGraph graph, INamedTypeSymbol declaring, List<GraphField> fields)
    {
        if (graph.Imported(declaring) is not { } imported)
        {
            return;
        }

        var properties = imported.GetMembers().OfType<IPropertySymbol>().Where(static property => property is { IsStatic: false, IsIndexer: false, SetMethod.IsInitOnly: false }).ToList();
        foreach (var field in imported.GetMembers().OfType<IFieldSymbol>().Where(static field => !field.IsStatic && !field.IsConst && !field.IsFixedSizeBuffer))
        {
            if (graph.Mapped(field.Type) is not { } type)
            {
                continue;
            }

            var stem = Stem(field.Name);
            var property = properties.Find(candidate => string.Equals(candidate.Name, stem, StringComparison.OrdinalIgnoreCase) && SymbolEqualityComparer.Default.Equals(candidate.Type, field.Type));
            var setter = property is null ? ((string, bool)?)null : (property.Name, property.SetMethod!.DeclaredAccessibility == Accessibility.Public);
            fields.Add(new GraphField(field.Name, property?.Name ?? field.Name, declaring, type, null) { Setter = setter, ReadOnly = field.IsReadOnly, Library = true });
        }
    }

    private static void Declared(ViewModelGraph graph, INamedTypeSymbol declaring, (Func<INamedTypeSymbol, string, bool> Kept, Func<ITypeSymbol, bool> Service) rules, List<GraphField> fields)
    {
        var source = graph.Source(declaring);
        var given = GivenMembers.Of(source, graph.Owning);
        GraphField Field(string name, string member, ITypeSymbol type, ISymbol? symbol, (bool Handed, bool Static) from, (string Name, bool Accessible)? setter)
        {
            var shared = Shared(type) && ((from.Handed && rules.Service(type)) || from.Static);
            return new(name, member, declaring, type, symbol)
            {
                Given = shared && !rules.Kept(declaring, member),
                Lent = shared && rules.Kept(declaring, member),
                Static = from.Static,
                Setter = setter,
            };
        }

        foreach (var field in source.GetMembers().OfType<IFieldSymbol>().Where(static field => !field.IsStatic && !field.IsConst && !field.IsFixedSizeBuffer))
        {
            var captured = Captured(field);
            var member = Member(graph, source, field);
            var handed = captured || Either(field, given.Given);
            var shared = Either(field, given.Shared);
            var symbol = field.AssociatedSymbol ?? (field.IsImplicitlyDeclared ? null : field);
            var made = Field(field.Name, member, field.Type, symbol, (handed, shared), Setter(graph, declaring, source, field));
            made.ReadOnly = field.IsReadOnly;
            made.Owns = Owns(graph, source, field);
            fields.Add(made);
        }

        var backed = new HashSet<ISymbol>(source.GetMembers().OfType<IFieldSymbol>().Select(static field => field.AssociatedSymbol).OfType<ISymbol>(), SymbolEqualityComparer.Default);
        foreach (var property in source.GetMembers().OfType<IPropertySymbol>().Where(property => !property.IsStatic && property.IsPartialDefinition && property.PartialImplementationPart is null && !backed.Contains(property) && Marked(property, Observable)))
        {
            var setter = (property.Name, property.SetMethod is { DeclaredAccessibility: Accessibility.Public or Accessibility.Internal });
            var made = Field("<" + property.Name + ">k__BackingField", property.Name, property.Type, property, (given.Given(property), given.Shared(property)), setter);
            made.Owns = graph.Created.Of(source, property.Type, [property]);
            fields.Add(made);
        }

    }

    private static byte Owns(ViewModelGraph graph, INamedTypeSymbol source, IFieldSymbol field)
    {
        if (Generated(field) is not null)
        {
            return 0;
        }

        var returning = field.AssociatedSymbol is null ? source.GetMembers().OfType<IPropertySymbol>().FirstOrDefault(candidate => Returns(graph, candidate, field)) : null;
        return graph.Created.Of(source, field.Type, new ISymbol?[] { field, field.AssociatedSymbol, returning }.OfType<ISymbol>().ToList());
    }

    /// <summary>The expression that creates an object of <paramref name="type"/> for a snapshot that holds one the models built anew do not.</summary>
    public static string Create(INamedTypeSymbol type, INamedTypeSymbol source)
    {
        var name = GraphTypes.Name(type);
        var required = Chain(source).Any(static declaring => declaring.GetMembers().Any(static member => member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true }));
        return source.InstanceConstructors.FirstOrDefault(static constructor => constructor.Parameters.Length == 0) is { } parameterless
            ? parameterless.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal && !required ? "new " + name + "()" : "{CTOR}"
            : "(" + name + ")global::System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(" + name + "))";
    }

    private static bool Either(IFieldSymbol field, Func<ISymbol, bool> test) => test(field) || (field.AssociatedSymbol is { } property && test(property));

    private static bool Captured(IFieldSymbol field) =>
        field.IsImplicitlyDeclared && field.Name.StartsWith("<", StringComparison.Ordinal) && field.Name.EndsWith(">P", StringComparison.Ordinal);

    /// <summary>The name a developer gives a field's member: its property's, the toolkit property's, a captured parameter's or the property that returns it.</summary>
    private static string Member(ViewModelGraph graph, INamedTypeSymbol source, IFieldSymbol field) =>
        field.AssociatedSymbol is IPropertySymbol property ? property.Name
        : Captured(field) ? field.Name.Substring(1, field.Name.Length - 3)
        : Generated(field) ?? source.GetMembers().OfType<IPropertySymbol>().FirstOrDefault(candidate => Returns(graph, candidate, field))?.Name ?? field.Name;

    private static IEnumerable<INamedTypeSymbol> Chain(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    /// <summary>Whether a given value of the type is an object others may share: a reference that is neither text nor a collection the model holds as its own data.</summary>
    private static bool Shared(ITypeSymbol type) =>
        type is { IsValueType: false, SpecialType: not SpecialType.System_String } and not IArrayTypeSymbol && GraphTypes.Item(type) is null
        && !type.AllInterfaces.Any(static face => face.OriginalDefinition.ToDisplayString() is "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>" or "System.Collections.Generic.IDictionary<TKey, TValue>");

    /// <summary>
    /// The property whose setter runs a field's change hooks: the auto-property it backs, the property a toolkit generates
    /// from it, or the property whose getter returns it; nothing when no hook watches the member.
    /// </summary>
    private static (string Name, bool Accessible)? Setter(ViewModelGraph graph, INamedTypeSymbol declaring, INamedTypeSymbol source, IFieldSymbol field)
    {
        var hooks = graph.Hooks(declaring);
        if (Generated(field) is { } generated)
        {
            return hooks.Builds(generated, field.Type).Count > 0 || hooks.Observed(generated) ? (generated, true) : null;
        }

        var property = field.AssociatedSymbol as IPropertySymbol ?? source.GetMembers().OfType<IPropertySymbol>().FirstOrDefault(candidate => Returns(graph, candidate, field));
        if (property is not { SetMethod: { IsInitOnly: false } setter } || (hooks.Builds(property.Name, field.Type).Count == 0 && !hooks.Observed(property.Name)))
        {
            return null;
        }

        return (property.Name, setter.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal);
    }

    private static bool Returns(ViewModelGraph graph, IPropertySymbol property, IFieldSymbol field)
    {
        foreach (var declaration in property.DeclaringSyntaxReferences.Select(static reference => reference.GetSyntax()).OfType<PropertyDeclarationSyntax>())
        {
            var getter = declaration.AccessorList?.Accessors.FirstOrDefault(static accessor => accessor.Keyword.ValueText == "get");
            var returned = declaration.ExpressionBody?.Expression ?? getter?.ExpressionBody?.Expression
                ?? (getter?.Body is { Statements.Count: 1 } body && body.Statements[0] is ReturnStatementSyntax { Expression: var value } ? value : null);
            if (returned is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } && graph.Owning(declaration.SyntaxTree) is { } bound
                && SymbolEqualityComparer.Default.Equals(bound.GetSemanticModel(declaration.SyntaxTree).GetSymbolInfo(returned).Symbol, field))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The name of the property a toolkit generates from a field (<c>[ObservableProperty]</c>, <c>[Reactive]</c>), or nothing for a plain field.</summary>
    private static string? Generated(IFieldSymbol field) =>
        Plans.PlanAccessors.Candidates([field]).FirstOrDefault(static candidate => candidate.Generated)?.Name;

    private static bool Marked(ISymbol symbol, string attribute) =>
        symbol.GetAttributes().Any(found => found.AttributeClass?.ToDisplayString() == attribute);
}

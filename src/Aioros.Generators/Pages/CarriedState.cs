using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// The state of a view model's type the web carries across posts, read at build time from its declarations: what the
/// desktop's instance keeps between clicks and a model created again for the next post would not hold. A member is
/// state when it can be written after the instance is built: a property with a public setter (a binding writes it), a
/// CommunityToolkit.Mvvm <c>[ObservableProperty]</c> or ReactiveUI <c>[Reactive]</c> member, and a property or field
/// the type's own code assigns after construction (<see cref="StateWrites"/>), in a command, a helper it calls or a
/// handler; a get-only list its code changes in place is refilled; and a get-only member holding a view model the type
/// creates for itself (<c>Board { get; } = new()</c>) is followed into. A computed property, data the instance was built
/// with, and services, commands and other objects are not state. Each member is written through its storage, the field
/// behind it, when the build can name it, so restoring it runs no setter and no <c>On…Changed</c> hook.
/// </summary>
internal sealed class CarriedState(Compilation compilation, ReferencedProjects? referenced, System.Threading.CancellationToken cancellationToken)
{
    private const string Observable = "CommunityToolkit.Mvvm.ComponentModel.ObservablePropertyAttribute";

    private const string Reactive = "ReactiveUI.SourceGenerators.ReactiveAttribute";

    private readonly Dictionary<string, List<CarriedEntry>> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ChangeHooks> _hooks = new(StringComparer.Ordinal);

    /// <summary>The state members of a type and those of its base types the app's sources declare, outermost base first.</summary>
    public List<CarriedEntry> Of(INamedTypeSymbol type)
    {
        var name = type.ToDisplayString();
        if (_entries.TryGetValue(name, out var found))
        {
            return found;
        }

        found = [];
        _entries[name] = found;
        var source = Source(type);
        foreach (var owner in Hierarchy(source).Reverse())
        {
            found.AddRange(Declared(owner, source.DeclaringSyntaxReferences.Length > 0 || owner.DeclaringSyntaxReferences.Length > 0));
        }

        return found;
    }

    /// <summary>What the change hooks of a type its sources declare write (<see cref="ChangeHooks"/>).</summary>
    public ChangeHooks Hooks(INamedTypeSymbol type)
    {
        var name = type.ToDisplayString();
        if (!_hooks.TryGetValue(name, out var hooks))
        {
            _hooks[name] = hooks = ChangeHooks.Of(Source(type), Owning);
        }

        return hooks;
    }

    /// <summary>Whether the type's declarations are read from source: the app's, or a referenced project's.</summary>
    public bool Read(INamedTypeSymbol type) => Source(type).DeclaringSyntaxReferences.Length > 0;

    /// <summary>The type as its own project's sources declare it: the app's symbol, or the one in a referenced project's compilation.</summary>
    public INamedTypeSymbol Source(INamedTypeSymbol type)
    {
        if (type.DeclaringSyntaxReferences.Length > 0 || referenced is null || type.ContainingAssembly is not { } assembly || !referenced.Builds(assembly.Name))
        {
            return type;
        }

        return referenced.Compilation(assembly.Name, cancellationToken)?.GetTypeByMetadataName(Metadata(type)) ?? type;
    }

    /// <summary>The compilation that binds a tree: the app's or a referenced project's.</summary>
    public Compilation? Owning(SyntaxTree tree) =>
        compilation.ContainsSyntaxTree(tree) ? compilation : referenced?.Owning(tree);

    private static string Metadata(INamedTypeSymbol type) =>
        type.ContainingType is { } outer ? Metadata(outer) + "+" + type.MetadataName
        : type.ContainingNamespace is { IsGlobalNamespace: false } space ? space.ToDisplayString() + "." + type.MetadataName
        : type.MetadataName;

    private static IEnumerable<INamedTypeSymbol> Hierarchy(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            if (current.DeclaringSyntaxReferences.Length == 0 && !SymbolEqualityComparer.Default.Equals(current, type))
            {
                yield break;
            }

            yield return current;
        }
    }

    private List<CarriedEntry> Declared(INamedTypeSymbol owner, bool fromSource)
    {
        var writes = fromSource && owner.DeclaringSyntaxReferences.Length > 0 ? StateWrites.Of(owner, Owning) : null;
        var stored = new HashSet<IFieldSymbol>(SymbolEqualityComparer.Default);
        var found = new List<CarriedEntry>();
        foreach (var property in owner.GetMembers().OfType<IPropertySymbol>().Where(static property => !property.IsStatic && !property.IsIndexer && property.GetMethod is not null && !property.IsOverride))
        {
            var storage = Storage(owner, property, writes is not null);
            if (storage.Field is { } field)
            {
                stored.Add(field);
            }

            found.AddRange(Entry(property, property.Name, property.Type, storage, writes));
        }

        foreach (var field in owner.GetMembers().OfType<IFieldSymbol>().Where(field => !field.IsStatic && !field.IsConst && !field.IsImplicitlyDeclared && !stored.Contains(field)))
        {
            found.AddRange(Field(field, writes));
        }

        return found;
    }

    /// <summary>A field's entry: the property a toolkit generates from it, or the field itself when the type's code changes it.</summary>
    private IEnumerable<CarriedEntry> Field(IFieldSymbol field, StateWrites? writes)
    {
        if (Generated(field) is { } generated)
        {
            return Entry(field, generated, field.Type, new CarriedSlot(generated, true, field), writes, observable: true);
        }

        var open = field.DeclaredAccessibility == Accessibility.Public;
        return writes is null ? [] : Entry(field, field.Name, field.Type, new CarriedSlot(open ? field.Name : null, open && !field.IsReadOnly, field), writes);
    }

    private IEnumerable<CarriedEntry> Entry(ISymbol member, string name, ITypeSymbol type, CarriedSlot storage, StateWrites? writes, bool observable = false)
    {
        var written = writes is not null && (writes.Assigns(member) || writes.AssignsNamed(name) || writes.Changes(member) || writes.ChangesNamed(name)
            || (storage.Field is { } field && (writes.Assigns(field) || writes.Changes(field))));
        if (Settable(member, name, storage, writes, observable))
        {
            yield return new CarriedEntry(name, type, storage, CarriedKind.Value, member) { Written = written };
        }
        else if (writes is not null && type.SpecialType != SpecialType.System_String && Held(member, name, type, storage, writes, observable) is { } kind)
        {
            yield return new CarriedEntry(name, type, storage, kind, member) { Written = written, Creates = writes.Creates(member) || (storage.Field is { } owned && writes.Creates(owned)) };
        }
        else if (writes is not null && Unrefillable(member, name, type, storage, writes, observable))
        {
            yield return new CarriedEntry(name, type, storage, CarriedKind.Items, member)
            {
                Written = true,
                Refused = "the web refills in place only the collections of System.Collections.Generic that are a list, a set, a dictionary, a stack, a queue or a linked list, and an ObservableCollection<T>",
            };
        }
    }

    /// <summary>Whether a get-only member is a collection the type's code changes in place that the web cannot refill (a <c>SortedSet&lt;T&gt;</c>), reported rather than dropped (GENERATOR-695).</summary>
    private static bool Unrefillable(ISymbol member, string name, ITypeSymbol type, CarriedSlot storage, StateWrites writes, bool observable) =>
        CarriedTypes.Sequence(type) && !CarriedTypes.Refillable(type)
        && (writes.Changes(member) || (storage.Field is { } changed && writes.Changes(changed)) || (observable && writes.ChangesNamed(name)));

    /// <summary>Whether a member can be written after the instance is built: a binding's public setter, a toolkit's observable member, or one the type's code assigns.</summary>
    private static bool Settable(ISymbol member, string name, CarriedSlot storage, StateWrites? writes, bool observable) =>
        observable || Marked(member, Observable) || Marked(member, Reactive)
        || member is IPropertySymbol { SetMethod: { IsInitOnly: false, DeclaredAccessibility: Accessibility.Public } } && storage.Writable
        || member is IFieldSymbol { IsReadOnly: false, DeclaredAccessibility: Accessibility.Public }
        || (writes is not null && storage.Writable && (writes.Assigns(member) || (storage.Field is { } field && writes.Assigns(field)) || writes.AssignsNamed(name)));

    /// <summary>How a get-only member's contents are state: a list the type's code changes or whose view models hold state, refilled; a view model the type creates for itself, followed into.</summary>
    private CarriedKind? Held(ISymbol member, string name, ITypeSymbol type, CarriedSlot storage, StateWrites writes, bool observable)
    {
        if (CarriedTypes.Refillable(type))
        {
            var changed = writes.Changes(member) || (storage.Field is { } held && writes.Changes(held)) || (observable && writes.ChangesNamed(name));
            return changed || (CarriedTypes.Item(type) is INamedTypeSymbol { TypeKind: TypeKind.Class } item && Read(item) && Of(item).Count > 0) ? CarriedKind.Items : null;
        }

        var built = writes.Owns(member) || (storage.Field is { } own && writes.Owns(own));
        if (!built)
        {
            return null;
        }

        if (type is INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false, IsRecord: false } nested && Read(nested) && !CarriedTypes.Collection(type))
        {
            return CarriedKind.Nested;
        }

        return Holds(type, 0) ? CarriedKind.Contents : null;
    }

    /// <summary>
    /// Whether a value the type's code builds holds view models whose state is carried in place: a list of them (or of
    /// records that hold them), or a record whose members do, as a room's lamps; never past a few levels.
    /// </summary>
    public bool Holds(ITypeSymbol type, int depth)
    {
        if (depth > 3)
        {
            return false;
        }

        if (CarriedTypes.Shape(type) is { } shape)
        {
            return !CarriedTypes.Keyed(shape) && CarriedTypes.Item(type) is INamedTypeSymbol { TypeKind: TypeKind.Class } item
                && (item.IsRecord ? Holds(item, depth + 1) : Read(item) && Of(item).Count > 0);
        }

        return type is INamedTypeSymbol { TypeKind: TypeKind.Class, IsRecord: true } record && Read(record)
            && Wrapped(record).Any(property => Holds(property.Type, depth + 1));
    }

    /// <summary>The public get-only or init-only properties of a record, which the web reads to reach what they hold and never sets.</summary>
    public static IEnumerable<IPropertySymbol> Wrapped(INamedTypeSymbol record) =>
        record.GetMembers().OfType<IPropertySymbol>().Where(static property => !property.IsStatic && !property.IsIndexer && property.GetMethod is { DeclaredAccessibility: Accessibility.Public }
            && property.SetMethod is null or { IsInitOnly: true });

    /// <summary>
    /// Where a property's value is stored: the field CommunityToolkit.Mvvm's partial property or an auto-property keeps it in
    /// (<c>&lt;Name&gt;k__BackingField</c>), or the field its getter returns; otherwise its own accessors.
    /// </summary>
    private CarriedSlot Storage(INamedTypeSymbol owner, IPropertySymbol property, bool fromSource)
    {
        var get = property.GetMethod is { DeclaredAccessibility: Accessibility.Public } ? property.Name : null;
        var set = property.SetMethod is { IsInitOnly: false, DeclaredAccessibility: Accessibility.Public };
        if (!fromSource)
        {
            return new CarriedSlot(get, set, null);
        }

        if (owner.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(field => SymbolEqualityComparer.Default.Equals(field.AssociatedSymbol, property)) is { } backing)
        {
            return new CarriedSlot(get, set, backing);
        }

        if (Marked(property, Observable) && property.IsPartialDefinition)
        {
            return new CarriedSlot(get, set, null) { Backing = "<" + property.Name + ">k__BackingField" };
        }

        return Returned(owner, property) is { } field ? new CarriedSlot(get, set, field) : new CarriedSlot(get, set, null) { Accessors = true };
    }

    /// <summary>The instance field of the type a property's getter returns as it is (<c>get => _name;</c>, <c>get { return _name; }</c>).</summary>
    private IFieldSymbol? Returned(INamedTypeSymbol owner, IPropertySymbol property)
    {
        foreach (var declaration in property.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(cancellationToken)).OfType<PropertyDeclarationSyntax>())
        {
            var returned = declaration.ExpressionBody?.Expression ?? Returned(declaration.AccessorList?.Accessors.FirstOrDefault(static accessor => accessor.Keyword.ValueText == "get"));
            if (returned is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } && Owning(declaration.SyntaxTree) is { } bound
                && bound.GetSemanticModel(declaration.SyntaxTree).GetSymbolInfo(returned, cancellationToken).Symbol is IFieldSymbol { IsStatic: false } field
                && SymbolEqualityComparer.Default.Equals(field.ContainingType, owner))
            {
                return field;
            }
        }

        return null;
    }

    private static ExpressionSyntax? Returned(AccessorDeclarationSyntax? getter) =>
        getter?.ExpressionBody?.Expression ?? (getter?.Body is { Statements.Count: 1 } body && body.Statements[0] is ReturnStatementSyntax { Expression: var value } ? value : null);

    /// <summary>The name of the property a toolkit generates from a field (<c>[ObservableProperty]</c>, <c>[Reactive]</c>), or nothing for a plain field.</summary>
    private static string? Generated(IFieldSymbol field) =>
        Plans.PlanAccessors.Candidates([field]).FirstOrDefault(static candidate => candidate.Generated)?.Name;

    private static bool Marked(ISymbol symbol, string attribute) =>
        symbol.GetAttributes().Any(found => found.AttributeClass?.ToDisplayString() == attribute);
}

/// <summary>How the web carries a state member: as a value, as the items of a list it refills, as the members of a view model it holds, as which item of a list it refers to, or as the state of the view models a value it builds holds, in place.</summary>
internal enum CarriedKind
{
    Value,
    Items,
    Nested,
    Reference,
    Contents,
}

/// <summary>A state member of a view model's type: its name (a property's, or a field's own), its type, where it is stored, how it is carried and its declaration.</summary>
internal sealed class CarriedEntry(string name, ITypeSymbol type, CarriedSlot storage, CarriedKind kind, ISymbol symbol)
{
    public string Name { get; } = name;

    public ITypeSymbol Type { get; } = type;

    public CarriedSlot Storage { get; } = storage;

    public CarriedKind Kind { get; } = kind;

    public ISymbol Symbol { get; } = symbol;

    /// <summary>For a reference, the list of the same owner whose item it refers to.</summary>
    public CarriedEntry? List { get; set; }

    /// <summary>For a reference to an item of a list each of <see cref="List"/>'s items holds (a row's cells), that list's member.</summary>
    public string? Within { get; set; }

    /// <summary>Whether the type's own code writes the member after the instance is built (a command, a handler), not only its constructor, its loader's <c>Receive</c> or a binding.</summary>
    public bool Written { get; set; }

    /// <summary>Whether the type's own code adds to the list objects it creates there, so the list owns its items (GENERATOR-692).</summary>
    public bool Creates { get; set; }

    /// <summary>For a list whose items the owner's other lists hold (a box of a shop's produce), those lists, which the owner builds once: its items travel as their places in them.</summary>
    public IReadOnlyList<CarriedEntry>? Sources { get; set; }

    /// <summary>For a list of value tuples a field of which is an item the owner's other lists hold, whether it travels as each tuple's fields, that item as its place in <see cref="Sources"/> (GENERATOR-694).</summary>
    public bool Tupled { get; set; }

    /// <summary>For a collection the owner's code changes in place that the web cannot refill, why, so it is reported rather than dropped (GENERATOR-695).</summary>
    public string? Refused { get; set; }

    /// <summary>For a reference to a node of a tree a list's items start, the code of a node <c>i</c>'s children, so the reference is its place among the tree's nodes.</summary>
    public string? Children { get; set; }

    /// <summary>For a static list a reference's items come from (<c>{x:Static}</c>), the code of the member that holds it.</summary>
    public string? Static { get; set; }
}

/// <summary>
/// Where a member is read and written: the public property of its name (and whether its setter is public), the field it
/// is stored in, or the name of the field a generator stores it in; <see cref="Accessors"/> when only its accessors can.
/// </summary>
internal sealed class CarriedSlot(string? property, bool settable, IFieldSymbol? field)
{
    public string? Property { get; } = property;

    public bool Settable { get; } = settable;

    public IFieldSymbol? Field { get; } = field;

    public string? Backing { get; set; }

    public bool Accessors { get; set; }

    /// <summary>Whether a value can be written into the member: through its field, or its public setter.</summary>
    public bool Writable => Field is not null || Backing is not null || Settable;
}

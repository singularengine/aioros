using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// The snapshot descriptor of each page (decision "The framework snapshots a page's view-model graph"): the graph's
/// types the models of its slots are, the fields its files forget (<c>a:Web.Forget</c>) and the given members they do
/// not keep (<c>a:Web.Keep</c>), and the members restored through their setters because their change hooks build what
/// the snapshot does not hold. State a page shows that the snapshot cannot hold is <c>AIOROS044</c> at its declaration,
/// once, unless every page that reaches it forgets it.
/// </summary>
internal sealed class SnapshotPages
{
    private readonly GeneratorOutput _output;
    private readonly Compilation _compilation;
    private readonly ReferencedProjects? _referenced;
    private readonly IReadOnlyDictionary<string, (string Path, string Text)> _sources;
    private readonly List<IReadOnlyList<(string Source, INamedTypeSymbol? Model)>> _pages = [];
    private readonly Dictionary<string, (List<string> Forgotten, List<(string Path, Location At)> Kept)> _files = new(StringComparer.Ordinal);
    private readonly Dictionary<int, Location> _shown = [];
    private readonly Dictionary<int, Location> _closures = [];
    private readonly HashSet<int> _rebuilt = [];
    private readonly Dictionary<string, INamedTypeSymbol> _subscribing = new(StringComparer.Ordinal);
    private readonly HashSet<int> _replayed = [];
    private ViewModelGraph _graph = null!;

    public SnapshotPages(GeneratorOutput output, Compilation compilation, ReferencedProjects? referenced, IReadOnlyDictionary<string, (string Path, string Text)> sources)
    {
        _output = output;
        _compilation = compilation;
        _referenced = referenced;
        _sources = sources;
    }

    /// <summary>The page's snapshot descriptor, as the generated member that holds it once every page is known (<see cref="Emit"/>).</summary>
    public string Initializer(IReadOnlyList<(string Source, INamedTypeSymbol? Model)> slots)
    {
        _pages.Add(slots);
        return SnapshotCode.Class + ".S" + Number(_pages.Count - 1);
    }

    /// <summary>
    /// The descriptor of a page's snapshot, as code, or <c>null</c> when no model of its slots has a graph: the root
    /// switches by slot, the fields it forgets or does not keep, and the members it restores through their setters.
    /// </summary>
    private string Descriptor(IReadOnlyList<(string Source, INamedTypeSymbol? Model)> slots)
    {
        var roots = slots.Select(slot => slot.Model is { } model ? _graph.Root(model) : null).ToList();
        if (roots.TrueForAll(static root => root is null))
        {
            return "null";
        }

        var forgotten = new HashSet<int>();
        var kept = new HashSet<int>();
        for (var slot = 0; slot < slots.Count; slot++)
        {
            if (slots[slot].Model is not { } model || !_sources.TryGetValue(slots[slot].Source, out var file))
            {
                continue;
            }

            var (forgets, keeps) = Lists(slots[slot].Source, file, model);
            forgotten.UnionWith(forgets.SelectMany(path => Keys(model, path)));
            foreach (var (path, at) in keeps)
            {
                Keep(model, path, at, kept);
            }
        }

        forgotten.UnionWith(_graph.Types.Where(static type => type.IsObject).SelectMany(type => type.Fields!.Select((field, index) => (field, Key: Key(type.Index, index))))
            .Where(found => found.field.Lent && !kept.Contains(found.Key)).Select(static found => found.Key));
        forgotten.UnionWith(Drawn());
        Reach(roots, forgotten, slots);
        var replays = Replays(forgotten);
        _replayed.UnionWith(replays);
        _rebuilt.UnionWith(replays.SelectMany(replay => Built(_graph.Types[replay >> 16], replay & 0xFFFF)));
        return "Page([" + string.Join(", ", roots.Select(static root => root is null ? "null" : SnapshotCode.Root(root))) + "], ["
            + string.Join(", ", forgotten.OrderBy(static key => key).Select(Number)) + "], [" + string.Join(", ", replays.Select(Number)) + "])";
    }

    /// <summary>
    /// The types a model is given by the app's container or a loader rather than builds: the parameters of the pages' and
    /// layouts' models' constructors and of their <c>Receive</c> methods. A field of one of these types that the model only
    /// ever assigns from what it was handed is a service or shared data, which the snapshot keeps as the model built anew has it.
    /// </summary>
    private HashSet<ITypeSymbol> Services() =>
        new(_pages.SelectMany(static slots => slots).Select(static slot => slot.Model).OfType<INamedTypeSymbol>()
            .SelectMany(static model => model.InstanceConstructors.Concat(model.GetMembers("Receive").OfType<IMethodSymbol>()))
            .SelectMany(static method => method.Parameters).Select(static parameter => parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)), SymbolEqualityComparer.Default);

    /// <summary>The types the container hands the pages' and layouts' models: their constructors' parameters.</summary>
    private HashSet<ITypeSymbol> Constructed() =>
        new(_pages.SelectMany(static slots => slots).Select(static slot => slot.Model).OfType<INamedTypeSymbol>()
            .SelectMany(static model => model.InstanceConstructors).SelectMany(static method => method.Parameters)
            .Select(static parameter => parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)), SymbolEqualityComparer.Default);

    /// <summary>Adds the generated code for every page added, and reports the state pages show that the snapshot cannot hold.</summary>
    public void Emit()
    {
        if (_pages.Count == 0)
        {
            return;
        }

        var named = KeptMembers.Named(_sources.Values.Select(static source => source.Text));
        var services = Services();
        _graph = new ViewModelGraph(_compilation, _referenced, (_, member) => named.Contains(member), type => services.Contains(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)), _output.CancellationToken);
        var descriptors = _pages.ConvertAll(Descriptor);
        var container = Constructed();
        GivenWalks.Walk(_graph, type => container.Contains(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)));
        _output.AddSource("AiorosSnapshot.g.cs", new SnapshotCode(_graph).Emit(Builders(), descriptors));
        foreach (var shown in _shown.OrderBy(static shown => shown.Key))
        {
            var key = shown.Key;
            var at = shown.Value;
            var type = _graph.Types[key >> 16];
            var field = type.Fields![key & 0xFFFF];
            _output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UncarriedState, Declared(field.Symbol) ?? at, field.Declaring.Name + "." + field.Member, field.Type.ToDisplayString(), field.Shape!.Why, field.Member));
        }

        foreach (var closure in _closures.Where(closure => !_rebuilt.Contains(closure.Key)).OrderBy(static closure => closure.Key))
        {
            var field = _graph.Types[closure.Key >> 16].Fields![closure.Key & 0xFFFF];
            _output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UncarriedClosures, Declared(field.Symbol) ?? closure.Value, field.Declaring.Name + "." + field.Member, field.Type.ToDisplayString(), field.Member));
        }

        ReportSubscriptions();
    }

    private (List<string> Forgotten, List<(string Path, Location At)> Kept) Lists(string source, (string Path, string Text) file, INamedTypeSymbol model)
    {
        if (!_files.TryGetValue(source, out var lists))
        {
            lists = KeptMembers.Lists(_output, _compilation, file.Path, file.Text, model);
            _files[source] = lists;
        }

        return lists;
    }

    /// <summary>The fields a member path from the model names, in every type of the graph its owner can be.</summary>
    private IEnumerable<int> Keys(INamedTypeSymbol model, string path)
    {
        var segments = path.Split('.');
        ITypeSymbol owner = model;
        for (var index = 0; index < segments.Length - 1; index++)
        {
            if (KeptMembers.Member(_compilation, owner, segments[index]) is not { } next)
            {
                return [];
            }

            owner = GraphTypes.Item(next) is { } item && next.SpecialType != SpecialType.System_String ? item : next;
        }

        var last = segments[segments.Length - 1];
        return _graph.Types.Where(type => type.IsObject && Derives(type.Symbol, owner))
            .SelectMany(type => type.Fields!.Select((field, index) => (field, index)).Where(found => found.field.Member == last || found.field.Name == last).Select(found => Key(type.Index, found.index)));
    }

    private void Keep(INamedTypeSymbol model, string path, Location at, HashSet<int> kept)
    {
        var keys = Keys(model, path).ToList();
        if (keys.Count == 0)
        {
            _output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnsupportedKeptMember, at, path, model.ToDisplayString(), "it stores no value of its own; keep the member that stores it"));
            return;
        }

        foreach (var key in keys)
        {
            var field = _graph.Types[key >> 16].Fields![key & 0xFFFF];
            if (field.Shape is { Kind: HeldAs.Keep } shape)
            {
                _output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnsupportedKeptMember, at, path, field.Type.ToDisplayString(), shape.Why ?? "it is part of what runs the view model (a service, a command, a delegate, a task or a framework object), which the model built anew holds again"));
            }

            kept.Add(key);
        }
    }

    /// <summary>Notes the fields of the types a page reaches that the snapshot cannot hold and the page does not forget.</summary>
    private void Reach(List<ValueShape?> roots, HashSet<int> forgotten, IReadOnlyList<(string Source, INamedTypeSymbol? Model)> slots)
    {
        var at = slots.Select(slot => _sources.TryGetValue(slot.Source, out var file) ? KeptMembers.DataType(file.Path, file.Text) : Location.None).LastOrDefault(static location => location != Location.None) ?? Location.None;
        var seen = new HashSet<int>();
        var shapes = new HashSet<int>();
        var pending = new Stack<ValueShape>(roots.OfType<ValueShape>());
        while (pending.Count > 0)
        {
            var shape = pending.Pop();
            if (!shapes.Add(shape.Id))
            {
                continue;
            }

            foreach (var inner in shape.Members.Select(static member => member.Shape).Concat(new[] { shape.Inner, shape.Pair?.Key, shape.Pair?.Value }.OfType<ValueShape>()))
            {
                pending.Push(inner);
            }

            foreach (var type in shape.Nodes.Concat(shape.Fallback is { } fallback ? [fallback.Type] : []).Where(type => seen.Add(type.Index)))
            {
                foreach (var held in Held(type, forgotten, at))
                {
                    pending.Push(held);
                }
            }
        }
    }

    /// <summary>Notes a type the page reaches, and the app's types it derives from, whose code may subscribe after an instance is built.</summary>
    private void Subscribing(GraphType type)
    {
        for (var current = type.Symbol as INamedTypeSymbol; current is not null && _graph.Own(current); current = current.BaseType)
        {
            _subscribing[current.OriginalDefinition.ToDisplayString()] = current;
        }
    }

    /// <summary>
    /// Reports each subscription the graph's code makes after an instance is built (<c>AIOROS107</c>), and those of a
    /// constructor with parameters of a type that code creates, once each; a replayed member's change hooks run again on
    /// the web, so what they subscribe is subscribed again (GENERATOR-710).
    /// </summary>
    private void ReportSubscriptions()
    {
        var replayed = _replayed.Select(key => _graph.Types[key >> 16].Fields![key & 0xFFFF]).ToLookup(static field => field.Declaring.OriginalDefinition.ToDisplayString(), static field => field.Member, StringComparer.Ordinal);
        var found = _subscribing.Select(type => LateSubscriptions.Of(_graph.Source(type.Value), _graph.Owning, new HashSet<string>(replayed[type.Key], StringComparer.Ordinal))).ToList();
        var created = new HashSet<ISymbol>(found.SelectMany(static each => each.Created), SymbolEqualityComparer.Default);
        var late = found.SelectMany(static each => each.Late)
            .Concat(found.SelectMany(static each => each.Built).Where(built => created.Contains(built.Type.OriginalDefinition)).Select(static built => (built.At, built.Event, built.Member)));
        foreach (var (at, subscribed, member) in late.GroupBy(static each => (each.At.GetLineSpan().Path, each.At.SourceSpan.Start)).Select(static group => group.First()).OrderBy(static each => each.At.GetLineSpan().Path, StringComparer.Ordinal).ThenBy(static each => each.At.SourceSpan.Start))
        {
            _output.ReportDiagnostic(Diagnostic.Create(Diagnostics.LateSubscription, at, subscribed, member));
        }
    }

    /// <summary>The shapes a type of the graph holds on the page, its unheld state noted.</summary>
    private IEnumerable<ValueShape> Held(GraphType type, HashSet<int> forgotten, Location at)
    {
        if (type.IsObject)
        {
            Subscribing(type);
        }

        if (type.Item is { } item)
        {
            yield return item;
        }

        foreach (var (_, part) in type.Parts ?? [])
        {
            yield return part;
        }

        for (var index = 0; index < (type.Fields?.Count ?? 0); index++)
        {
            var field = type.Fields![index];
            var key = Key(type.Index, index);
            if (forgotten.Contains(key) || field.Shape is not { } held)
            {
                continue;
            }

            if (held.Why is not null && (held.Kind == HeldAs.Keep || (held.Nodes.Count == 0 && held.Fallback is null)) && !_shown.ContainsKey(key) && Written(field))
            {
                _shown[key] = at;
            }

            if (!_closures.ContainsKey(key) && field.Symbol is IFieldSymbol or IPropertySymbol && Closures(field.Type) && Rewritten(field))
            {
                _closures[key] = at;
            }

            yield return held;
        }
    }

    /// <summary>Whether a value of the type is a delegate or holds delegates: a lambda, a method group, a list or a dictionary of them.</summary>
    private static bool Closures(ITypeSymbol type) => type switch
    {
        { TypeKind: TypeKind.Delegate } or { SpecialType: SpecialType.System_Delegate or SpecialType.System_MulticastDelegate } => true,
        IArrayTypeSymbol array => Closures(array.ElementType),
        INamedTypeSymbol { IsGenericType: true } named when !GraphTypes.Environment(named) && !named.ToDisplayString().StartsWith("System.Threading.Tasks.", StringComparison.Ordinal) => named.TypeArguments.Any(Closures),
        _ => false,
    };

    /// <summary>
    /// Whether the model's own code writes a field after the instance is built, as a view's code-behind handing it a
    /// callback does not: the property it backs is assigned or changed, or the field is changed in place or, without a
    /// property, assigned (a property's own setter writing its field is no write).
    /// </summary>
    private bool Rewritten(GraphField field)
    {
        var writes = _graph.Writes(field.Declaring);
        var property = field.Member == field.Name ? null : field.Declaring.GetMembers(field.Member).OfType<IPropertySymbol>().FirstOrDefault();
        return property is not null && (writes.Assigns(property) || writes.Changes(property))
            || field.Symbol is IFieldSymbol symbol && (writes.Changes(symbol) || property is null && writes.Assigns(symbol))
            || field.Symbol is IPropertySymbol own && (writes.Assigns(own) || writes.Changes(own))
            || writes.AssignsNamed(field.Member) || writes.ChangesNamed(field.Member);
    }

    /// <summary>Whether the model's code or a binding writes a field after the instance is built.</summary>
    private bool Written(GraphField field) => field.Symbol switch
    {
        IPropertySymbol { SetMethod: { IsInitOnly: false, DeclaredAccessibility: Accessibility.Public } } => true,
        IFieldSymbol symbol when symbol.GetAttributes().Any(static attribute => attribute.AttributeClass?.Name is "ObservablePropertyAttribute" or "ReactiveAttribute") => true,
        { } symbol => _graph.Writes(field.Declaring) is var writes && (writes.Assigns(symbol) || writes.Changes(symbol) || writes.AssignsNamed(field.Member) || writes.ChangesNamed(field.Member)),
        _ => false,
    };

    /// <summary>The members whose setters a restore runs on this page: their hooks build what it does not hold, or a ReactiveUI pipeline observes them.</summary>
    private List<int> Replays(HashSet<int> forgotten)
    {
        var replays = new List<int>();
        foreach (var type in _graph.Types.Where(static type => type.IsObject))
        {
            for (var index = 0; index < type.Fields!.Count; index++)
            {
                var field = type.Fields[index];
                if (field.Setter is not { } setter)
                {
                    continue;
                }

                if (field.Library)
                {
                    replays.Add(Key(type.Index, index));
                    continue;
                }

                var hooks = _graph.Hooks(field.Declaring);
                var built = Built(type, index).ToList();
                if (hooks.Observed(setter.Name) || built.Exists(key => forgotten.Contains(key) || Rebuilt(type.Fields[key & 0xFFFF])))
                {
                    replays.Add(Key(type.Index, index));
                }
            }
        }

        return replays;
    }

    /// <summary>
    /// The fields a member's change hooks build whose objects hold drawings (an Avalonia object such as a geometry or a
    /// brush, which the snapshot never writes): restoring them would leave their drawings as the new model built them for
    /// other values, so they are left out of the snapshot and built again by replaying the member.
    /// </summary>
    private IEnumerable<int> Drawn() =>
        _graph.Types.Where(static type => type.IsObject)
            .SelectMany(type => Enumerable.Range(0, type.Fields!.Count).SelectMany(index => Built(type, index)).Where(key => Draws(type.Fields[key & 0xFFFF].Shape, [])))
            .Distinct();

    private static bool Draws(ValueShape? shape, HashSet<GraphType> seen)
    {
        if (shape is null || shape.Kind == HeldAs.Keep)
        {
            return false;
        }

        var types = shape.Fallback is { } fallback ? shape.Nodes.Append(fallback.Type) : shape.Nodes;
        return types.Any(type => seen.Add(type) && (type.Fields?.Exists(field => Drawing(field) || Draws(field.Shape, seen)) == true || Draws(type.Item, seen)))
            || Draws(shape.Inner, seen) || (shape.Pair is { } pair && (Draws(pair.Key, seen) || Draws(pair.Value, seen))) || shape.Members.Exists(member => Draws(member.Shape, seen));
    }

    private static bool Drawing(GraphField field) =>
        field.Shape is { Kind: HeldAs.Keep } && !field.Given && field.Type is INamedTypeSymbol { TypeKind: TypeKind.Class } type
        && type.ContainingNamespace?.ToDisplayString().StartsWith("Avalonia", StringComparison.Ordinal) == true;

    /// <summary>
    /// Whether a field a hook builds is one the snapshot leaves as the new model has it and the model owns: not a given
    /// object (a service), nor the plumbing of work already pending (a cancellation source, a task, a timer), which
    /// belongs to the request that started it.
    /// </summary>
    private static bool Rebuilt(GraphField field) =>
        field.Shape is { Kind: HeldAs.Keep } && !field.Given && !Pending(field.Type);

    private static bool Pending(ITypeSymbol type) =>
        type.OriginalDefinition.ToDisplayString() is "System.Threading.CancellationTokenSource" or "System.Threading.Tasks.Task" or "System.Threading.Tasks.Task<TResult>"
            or "System.Threading.Tasks.ValueTask" or "System.Threading.Tasks.ValueTask<TResult>" or "System.Threading.ITimer" or "System.Threading.Timer";

    /// <summary>The fields each member's hooks build, by member, for those whose built fields a post may leave out for their size.</summary>
    private IEnumerable<(int Key, IReadOnlyList<int> Built)> Builders() =>
        _graph.Types.Where(static type => type.IsObject)
            .SelectMany(type => type.Fields!.Select((field, index) => (Key: Key(type.Index, index), Built: (IReadOnlyList<int>)[.. Built(type, index)])))
            .Where(static found => found.Built.Count > 0);

    private IEnumerable<int> Built(GraphType type, int index)
    {
        var field = type.Fields![index];
        if (field.Setter is not { } setter)
        {
            return [];
        }

        var names = _graph.Hooks(field.Declaring).Builds(setter.Name, field.Type);
        return type.Fields.Select((other, position) => (other, position))
            .Where(found => found.position != index && (names.Contains(found.other.Member) || names.Contains(found.other.Name)))
            .Select(found => Key(type.Index, found.position));
    }

    private static bool Derives(ITypeSymbol type, ITypeSymbol owner)
    {
        var target = owner.OriginalDefinition;
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, target))
            {
                return true;
            }
        }

        return type.AllInterfaces.Any(face => SymbolEqualityComparer.Default.Equals(face.OriginalDefinition, target));
    }

    /// <summary>Where a member is declared, as a location in its file the diagnostic can name whatever compilation the file belongs to.</summary>
    private static Location? Declared(ISymbol? symbol) =>
        symbol?.Locations.FirstOrDefault(static location => location.IsInSource) is { SourceTree: { } tree } location
            ? Location.Create(tree.FilePath, location.SourceSpan, location.GetLineSpan().Span)
            : null;

    private static int Key(int type, int field) => (type << 16) | field;

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}

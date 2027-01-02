using System.Collections.Immutable;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Html.Looks;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// Records a page's plan while the writers write it: literal text, and a slot at every value that comes from a binding
/// the plan follows from its scopes (<see cref="PlanScopes"/>, <see cref="BindingPaths"/>), or the reason the plan cannot.
/// Outside a recording it writes every value as it is now.
/// </summary>
internal sealed class PlanRecorder
{
    private readonly PlanBuilder _builder = new();
    private readonly PlanScopes _scopes;
    private readonly FollowedBindings _followed;
    private readonly BindingPaths _paths;
    private readonly HashSet<string> _popovers = new(StringComparer.Ordinal);
    private readonly bool _planning;
    private int _constant;

    /// <summary>The length from which a literal of a render that keeps no plan is a node of its own instead of a copy into the text before it.</summary>
    private const int ApartLength = 16 * 1024;

    public PlanRecorder(bool planning, object? root)
    {
        _planning = planning;
        _scopes = new PlanScopes(root);
        _followed = new FollowedBindings(LocalPath);
        _paths = new BindingPaths(_scopes, _followed, FailAt, LocalPath);
    }

    /// <summary>Whether bindings become slots: true while a plan is recorded, outside the parts that only read constants.</summary>
    public bool Planning => _planning && _constant == 0;

    /// <summary>Whether a plan is being recorded, constant parts included.</summary>
    public bool Recording => _planning;

    public string? Failure { get; private set; }

    /// <summary>Whether the render answers a design request, so the controls' elements carry their place in the XAML (<see cref="Html.DesignMarks"/>).</summary>
    public bool Design { get; init; }

    /// <summary>The mark the next element opened carries, in a design render.</summary>
    public string? Mark { get; set; }

    /// <summary>The <c>dir</c> of the control being written, which the next element opened carries when the control's writer writes no attributes of its own (<see cref="Html.HtmlContext.Attributes"/>).</summary>
    public (Control Control, string Text)? Flow { get; set; }

    /// <summary>The control whose <c>dir</c> an element opened has carried, so its own attributes do not write it again.</summary>
    public Control? Directed { get; private set; }

    private string Marked(string text)
    {
        var pending = (Design ? Mark : null) + Flow?.Text;
        if (pending.Length == 0 || Html.DesignMarks.Place(text, pending) is not { } marked)
        {
            return text;
        }

        Mark = Design ? null : Mark;
        (Directed, Flow) = Flow is { } flow ? (flow.Control, null) : (Directed, Flow);
        return marked;
    }

    /// <summary>What the page's author should know about its plan, though it works.</summary>
    public ImmutableArray<string> Warnings => [.. _warnings];

    private readonly HashSet<string> _warnings = new(StringComparer.Ordinal);

    /// <summary>Notes something the page's author should know, once for a page.</summary>
    public void Warn(string warning) => _warnings.Add(warning);

    /// <summary>Where in the XAML the element being written when the plan failed is (<see cref="SourcePositions"/>).</summary>
    public SourcePosition? FailureAt { get; private set; }

    public object? Scope => _scopes.Current;

    /// <summary>Where the write echoes what it writes while a container query's states are compared (<see cref="Html.Variants.QueryOutputs"/>).</summary>
    public Html.Variants.QueryOutputs? Echo { get; set; }

    public void Literal(string text)
    {
        Echo?.Write(text);
        Written(text);
    }

    private void Written(string text)
    {
        if (Design || Flow is not null)
        {
            text = Marked(text);
        }

        var mark = text.IndexOf(PopoverMarks.Open);
        if (mark < 0 && !_planning && text.Length >= ApartLength)
        {
            _builder.LiteralApart(text);
            return;
        }

        if (mark < 0)
        {
            _builder.Literal(text);
            return;
        }

        var end = text.IndexOf(PopoverMarks.Close, mark);
        _builder.Literal(text.AsSpan(0, mark));
        var key = text[(mark + 1)..end];
        _builder.Add(new PopoverNode(key, _popovers.Add(key)));
        Written(text[(end + 1)..]);
    }

    /// <summary>The popovers whose ids are reserved so far, for a write whose output is dropped again (<see cref="ForgetPopovers"/>).</summary>
    public string[] Popovers() => [.. _popovers];

    /// <summary>Forgets the popovers reserved since <see cref="Popovers"/> gave these, so they are reserved again where they next appear.</summary>
    public void ForgetPopovers(string[] kept) => _popovers.IntersectWith(kept);

    public void Text(string? text)
    {
        var encoded = CssValues.Encode(text);
        Echo?.Write(encoded);
        _builder.Literal(encoded);
    }

    public void Id(SlotSpec? field = null, string? key = null, bool button = false, uint command = 0, int? fixedId = null, bool optional = false, bool reserved = false, bool overlaid = false)
    {
        Echo?.Node(nameof(IdNode));
        _builder.Add(field is null && key is null && !button && fixedId is null && !optional && !reserved && !overlaid ? IdNode.Instance : new IdNode { Field = field, Key = key, Button = button, Command = command, Fixed = fixedId, Optional = optional, Reserved = reserved, Overlaid = overlaid, Overlay = Overlay });
    }

    /// <summary>The key of the flyout being written whose popover the plan writes open for a post from its content (<see cref="Runtime.Rendering.KeptOpenNode"/>), which every id written in it carries, or nothing.</summary>
    public string? Overlay { get; set; }

    public void Add(IPlanNode node)
    {
        Echo?.Node(node.GetType().Name);
        _builder.Add(node switch
    {
        LearnedNode { At: null } learned => learned with { At = SourcePositions.Of(null, _writing) },
        TypeSwitchNode { Exact: true, At: null } types => types with { At = SourcePositions.Of(null, _writing) },
        _ => node,
    });
    }

    public void Value(AvaloniaObject target, AvaloniaProperty property, ValueFormat format = ValueFormat.Text, string? argument = null)
    {
        if (Planning && ValueSlots.Write(this, target, property, format, argument))
        {
            return;
        }

        var text = ValueFormats.Apply(format, target.GetValue(property), argument);
        if (format is ValueFormat.Icon or ValueFormat.SvgPaintDefs or ValueFormat.SpannedGradient)
        {
            Literal(text);
        }
        else
        {
            Text(text);
        }
    }

    /// <summary>
    /// A value a style's setter binds to the target's data context, as the slot of its path from the current scope; the
    /// plan fails for a binding it cannot read that way (a converter, a path that is not a member path, another scope).
    /// </summary>
    /// <summary>
    /// Writes a bound value formatted from the model's own value, not the property's converted one, so the render the plan
    /// is checked against formats what the plan's slot reads (path data as the text the model holds, not the geometry
    /// Avalonia parsed from it).
    /// </summary>
    public void ModelValue(AvaloniaObject target, AvaloniaProperty property, ValueFormat format, string? argument = null)
    {
        if (Planning && ValueSlots.Write(this, target, property, format, argument))
        {
            return;
        }

        var binding = LocalBindings.Of(target, property);
        var value = target is StyledElement { DataContext: { } scope } && binding is IDescription { Description: { } path } && ElementBindings.IsSimplePath(path) && BindingFormats.Converter(binding) is null
            ? Slots.Path(path).Getter(scope)
            : target.GetValue(property);
        Text(ValueFormats.Apply(format, value, argument));
    }

    public void StyledValue(AvaloniaObject target, AvaloniaProperty property, ValueFormat format)
    {
        if (Planning && _paths.StyledPath(target, property) is { } path)
        {
            _followed.Follow(target, property);
            var slot = Slots.Path(path);
            var formatted = ValueFormats.Of(format);
            Add(new ValueNode(slot.Getter, formatted.Formatter) { Source = slot.Spec, FormatSpec = formatted.Spec });
            return;
        }

        Text(ValueFormats.Apply(format, target.GetValue(property)));
    }

    public Slot? BoundFlag(AvaloniaObject target, AvaloniaProperty property) => ValueSlots.Flag(this, target, property);

    /// <summary>
    /// The path of a control's bound <c>DataContext</c>, read from its parent's data context, which must be the current
    /// scope; the control and its descendants then read the value at that path.
    /// </summary>
    public string? ContextPath(Control control) => Planning ? _paths.ContextPath(control) : null;

    /// <summary>The path of a binding that negates it (<c>{Binding !Path}</c>), followed, or nothing for any other binding.</summary>
    public string? NegatedPath(AvaloniaObject target, AvaloniaProperty property) => Planning ? _paths.NegatedPath(target, property) : null;

    /// <summary>The path of a binding that negates it twice (<c>{Binding !!Path}</c>), followed, or nothing for any other binding.</summary>
    public string? DoublyNegatedPath(AvaloniaObject target, AvaloniaProperty property) => Planning ? _paths.DoublyNegatedPath(target, property) : null;

    /// <summary>
    /// The path a bound flag reads, with the negations Avalonia applies to it (<see cref="Flags.Logical"/>): <c>!Path</c>
    /// for a negated binding, <c>!!Path</c> for a doubly negated one, and the bound path otherwise.
    /// </summary>
    public string? FlagPath(AvaloniaObject target, AvaloniaProperty property) => Negations(target, property) ?? BoundPath(target, property);

    /// <summary>The path of a negated or doubly negated binding written with its negations (<c>!Path</c>, <c>!!Path</c>), or nothing for any other binding.</summary>
    public string? Negations(AvaloniaObject target, AvaloniaProperty property) =>
        NegatedPath(target, property) is { } negated ? "!" + negated
        : DoublyNegatedPath(target, property) is { } doubled ? "!!" + doubled
        : null;

    public string? BoundPath(AvaloniaObject target, AvaloniaProperty property) => Planning ? _paths.BoundPath(target, property) ?? LocalPath(target, property) : null;

    /// <summary>The bound path without its converter, for the slots that run the converter themselves.</summary>
    public string? RawBoundPath(AvaloniaObject target, AvaloniaProperty property) => Planning ? _paths.RawBoundPath(target, property) ?? LocalPath(target, property) : null;

    public string? PathOf(AvaloniaObject target, AvaloniaProperty property) => Planning ? _paths.PathOf(target, property) ?? LocalPath(target, property) : null;

    /// <summary>The page's local inputs and their keys (<see cref="Forms.LocalInputs"/>), whose value properties the plan reads from the page's own state.</summary>
    public ImmutableDictionary<AvaloniaObject, Forms.LocalInput> Locals { get; init; } = ImmutableDictionary<AvaloniaObject, Forms.LocalInput>.Empty;

    private string? LocalPath(AvaloniaObject target, AvaloniaProperty property) =>
        !Planning || !Locals.TryGetValue(target, out var local) || target is not Control control ? null
        : Forms.LocalInputs.Value(control) == property ? Aioros.Runtime.Slots.LocalPaths.Of(local.Key, Forms.LocalInputs.Type(property), Forms.LocalInputs.Initial(control, property), local.Guaranteed)
        : Forms.LocalInputs.Second(control) == property ? Aioros.Runtime.Slots.LocalPaths.Of(local.Key + 1, property.PropertyType, control.GetValue(property), local.Guaranteed)
        : null;

    /// <inheritdoc cref="BindingPaths.AncestorPath"/>
    public string? AncestorPath(AvaloniaObject target, string description) => _paths.AncestorPath(target, description);

    /// <inheritdoc cref="BindingPaths.TemplateShown"/>
    public (StyledElement Parent, AvaloniaProperty Property)? TemplateShown(AvaloniaObject target, AvaloniaProperty property) => _paths.TemplateShown(target, property);

    public bool InScope(AvaloniaObject target) => _scopes.InScope(target);

    /// <inheritdoc cref="PlanScopes.PathType"/>
    public Type? PathType(string path) => _scopes.PathType(path);

    /// <inheritdoc cref="FollowedBindings.Follow"/>
    public void Follow(AvaloniaObject target, AvaloniaProperty property) => _followed.Follow(target, property);

    /// <inheritdoc cref="FollowedBindings.IsFollowed"/>
    public bool IsFollowed(AvaloniaObject target, AvaloniaProperty property) => _followed.IsFollowed(target, property);

    /// <inheritdoc cref="FollowedBindings.Presented"/>
    public void Presented(AvaloniaObject presenter, AvaloniaProperty property) => _followed.Presented(presenter, property);

    /// <inheritdoc cref="FollowedBindings.Learning"/>
    public IDisposable Learning(AvaloniaObject target, AvaloniaProperty property) => _followed.Learning(target, property);

    /// <summary>Whether the plan is learning the property's values, each case written with the value Avalonia's binding gave as a constant.</summary>
    public bool IsLearning(AvaloniaObject target, AvaloniaProperty property) => _followed.IsLearning(target, property);

    /// <inheritdoc cref="FollowedBindings.ReadsModel"/>
    public bool ReadsModel(AvaloniaObject target, AvaloniaProperty property) => _followed.ReadsModel(target, property);

    /// <inheritdoc cref="FollowedBindings.FollowsConstantElement"/>
    public bool FollowsConstantElement(AvaloniaObject target, AvaloniaProperty property) => _followed.FollowsConstantElement(target, property);

    /// <inheritdoc cref="FollowedBindings.Written"/>
    public void Written(Control control) => _followed.Written(control);

    /// <summary>
    /// Fails the plan on every binding of a written control (or of an object it holds, such as a transform) that no slot
    /// reads: such a value would be frozen at the compiled model's.
    /// </summary>
    public void FailOnUnfollowed(global::Avalonia.Controls.Control root)
    {
        if (ModelWatchers.Of(root) is { } watcher)
        {
            FailAt($"{watcher.Handler} handles the model's PropertyChanged in the app's code, which changes the page where no binding says so and the plan cannot follow it", watcher.Control);
        }

        foreach (var (reason, control) in _followed.Unfollowed().ToList())
        {
            var subject = reason[..(reason.IndexOf(" is bound", StringComparison.Ordinal) + " is bound".Length)];
            var at = SourcePositions.Of(control, _writing);
            if (!_failures.Any(failure => failure.At == at && failure.Reason.StartsWith(subject, StringComparison.Ordinal)))
            {
                FailAt(reason, control);
            }
        }
    }

    /// <summary>
    /// How a templated control's template reads its property: whether some part binds it, and whether every binding of a
    /// part that reads it (alone or in a <c>MultiBinding</c>) is a followed slot.
    /// </summary>
    public (bool Read, bool Slotted) TemplateReads(StyledElement control, AvaloniaProperty property)
    {
        var readers = Readers(control, property);
        return (readers.Count > 0, readers.All(reader => _followed.IsFollowed(reader.Part, reader.Read) && (TemplateShown(reader.Part, reader.Read) is not null || _followed.IsPresented(reader.Part, reader.Read))));
    }

    /// <summary>Whether some part of the control's template binds the property, and a slot follows every such binding, through a converter or not.</summary>
    public bool TemplateFollows(StyledElement control, AvaloniaProperty property) =>
        Readers(control, property) is { Count: > 0 } readers && readers.All(reader => _followed.IsFollowed(reader.Part, reader.Read));

    private static List<(StyledElement Part, AvaloniaProperty Read)> Readers(StyledElement control, AvaloniaProperty property) =>
        [.. ((Visual)control).GetVisualDescendants().OfType<StyledElement>().Where(part => ReferenceEquals(part.TemplatedParent, control))
            .SelectMany(part => AvaloniaPropertyRegistry.Instance.GetRegistered(part).Concat(AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(part.GetType()))
                .Where(read => BindingOperations.GetBindingExpressionBase(part, read) is { } expression && TemplateBindings.Reads(expression, control, property))
                .Select(read => (part, read)))];

    public void Begin(object? scope) => Begin(scope, null);

    /// <summary>Starts a scope, with the type its member declares when the scope is null, so the plan can tell the types it reads.</summary>
    public void Begin(object? scope, Type? declared)
    {
        _builder.Begin();
        _scopes.Push(scope, declared);
    }

    public ImmutableArray<IPlanNode> End()
    {
        _scopes.Pop();
        return _builder.End();
    }

    /// <summary>Starts a view's body: its model is the scope, and no binding inside it may read a scope of its host.</summary>
    public void BeginView(object? scope)
    {
        _builder.Begin();
        _scopes.PushView(scope);
    }

    public ImmutableArray<IPlanNode> EndView()
    {
        _scopes.PopView();
        return _builder.End();
    }

    public void Fail(string reason) => FailAt(reason, _writing.Count == 0 ? null : _writing.Peek());

    private void FailAt(string reason, AvaloniaObject? element)
    {
        var at = SourcePositions.Of(element, _writing);
        if (Failure is null)
        {
            Failure = reason;
            FailureAt = at;
        }

        var failure = new PlanFailure(reason, at);
        if (!_failures.Contains(failure))
        {
            _failures.Add(failure);
        }
    }

    private readonly List<PlanFailure> _failures = [];

    /// <summary>The page with what its compile reports: where it failed, every reason it failed in the order the page was written (<see cref="CompiledPage.Failures"/>), and its warnings.</summary>
    public CompiledPage Reported(CompiledPage page) => page with { FailureAt = FailureAt, Failures = [.. _failures], Warnings = Warnings };

    private readonly Stack<AvaloniaObject> _writing = new();

    /// <summary>Notes the control being written, so a failure while it is written names its place in the XAML, until <see cref="DoneWriting"/>.</summary>
    public void Writing(Control control) => _writing.Push(control);

    public void DoneWriting() => _writing.Pop();

    /// <summary>Lets the bindings of an element's template read its properties while its writer computes what they give for each render.</summary>
    public IDisposable Computing(AvaloniaObject element)
    {
        _paths.Computed.Add(element);
        return new Undo(() => _paths.Computed.Remove(element));
    }

    private sealed class Undo(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }

    /// <summary>Runs a write the plan may still take back, and gives the reason it failed, if it did, without failing the plan.</summary>
    public string? Attempt(Action write)
    {
        var (kept, keptAt, count) = (Failure, FailureAt, _failures.Count);
        Failure = null;
        try
        {
            write();
            return Failure;
        }
        finally
        {
            (Failure, FailureAt) = (kept, keptAt);
            _failures.RemoveRange(count, _failures.Count - count);
        }
    }

    /// <summary>
    /// Writes a part whose data is a constant of the page (content set in the XAML, not bound, with the template its type
    /// takes) as Avalonia renders it, as a resource is: its bindings read that constant and no model, so every render
    /// writes the same. A binding in it that reads the scope's model or another element fails the plan instead.
    /// </summary>
    public void WriteConstant(Visual root, Action write)
    {
        if (!Planning)
        {
            write();
            return;
        }

        foreach (var element in root.GetSelfAndVisualDescendants().OfType<StyledElement>())
        {
            foreach (var property in AvaloniaPropertyRegistry.Instance.GetRegistered(element).Concat(AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(element.GetType())))
            {
                if (LocalBindings.Of(element, property) is { } binding
                    && ((binding as IDescription)?.Description is not { } path || !ElementBindings.IsSimplePath(path) || _scopes.Holds(element.DataContext)))
                {
                    Fail($"{element.GetType().Name}.{property.Name} is bound in the template of a constant content to '{(binding as IDescription)?.Description}', which reads more than that content");
                    return;
                }
            }
        }

        _constant++;
        try
        {
            write();
        }
        finally
        {
            _constant--;
        }
    }

    /// <summary>
    /// Writes a part built for no item, whose bindings read nothing (a data grid's editing template, which the browser
    /// copies into the cell it edits and fills), as the constant markup it is: every render writes the same.
    /// </summary>
    public void WriteUnread(Action write)
    {
        _constant++;
        try
        {
            write();
        }
        finally
        {
            _constant--;
        }
    }

    public ImmutableArray<IPlanNode> Build() => _builder.Build();

    /// <inheritdoc cref="PlanBuilder.Cut"/>
    public int Cut() => _builder.Cut();

    /// <inheritdoc cref="PlanBuilder.Mark"/>
    public (int Depth, int Count, int Offset) Place() => _builder.Mark();

    /// <inheritdoc cref="PlanBuilder.Rewrite"/>
    public int Rewrite((int Depth, int Count, int Offset) mark, Func<string, string> rewrite) => _builder.Rewrite(mark, rewrite);

    /// <summary>
    /// Writes declarations into the inline style of the first element opened since <paramref name="mark"/>, at the end of
    /// its own style or as a style of its own: whether such an element was there to take them (<see cref="OpenedTags"/>).
    /// </summary>
    public bool StyleFirst((int Depth, int Count, int Offset) mark, Action declarations)
    {
        if (_builder.Detach(mark) is not { } taken)
        {
            return false;
        }

        var at = OpenedTags.StyleAt(taken);
        for (var index = 0; index < taken.Length; index++)
        {
            if (index != at?.Node || taken[index] is not LiteralNode literal)
            {
                Readd(taken[index]);
                continue;
            }

            _builder.Literal(literal.Text[..at.Value.At]);
            Literal(at.Value.Own ? ";" : " style=\"");
            declarations();
            Literal(at.Value.Own ? string.Empty : "\"");
            _builder.Literal(literal.Text[at.Value.At..]);
        }

        return at is not null;
    }

    private void Readd(IPlanNode node)
    {
        if (node is LiteralNode literal)
        {
            _builder.Literal(literal.Text);
        }
        else
        {
            _builder.Add(node);
        }
    }

    /// <summary>Whether the write reserved no popover and noted no warning or failure.</summary>
    public bool Untouched => _popovers.Count == 0 && _warnings.Count == 0 && Failure is null;
}

using System.Collections;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;

namespace Aioros.Avalonia.Html;

/// <summary>
/// The controls a render writes as form fields, in the order their ids are reserved, each with the token that names it in
/// the form: its id in the page, or its view's slot and its id inside that view, numbered as <see cref="HtmlOutput"/> does.
/// </summary>
internal sealed class FormFields : IReadOnlyList<Control>
{
    private readonly List<Control> _controls = [];
    private readonly List<object?> _contexts = [];
    private readonly List<System.Windows.Input.ICommand?> _commands = [];
    private readonly List<SlotField?> _slots = [];
    private readonly List<KeyBinding?> _keys = [];
    private readonly List<(int View, string? Item, int Id, bool Button, UInt128? Key, bool Listed)> _tokens = [];
    private readonly List<bool> _inert = [];
    private readonly Stack<(int View, string? Item, int Next, int Buttons, UInt128? Key, RegionShape Shape, Control? Root, int Fixed, int Planned)> _outer = new();
    private readonly Dictionary<(int View, string? Item, int Id, bool Button), Control> _taken = [];
    private readonly Dictionary<Control, int> _fixed = [];
    private readonly Dictionary<Control, (Control Field, object? Context)> _members = [];
    private Control? _root;
    private readonly Dictionary<ViewTarget, string> _shapes = [];
    private RegionShape _shape = new(ItemKeys.Basis, false, 0, -1);
    private int _view = -1;
    private string? _item;
    private int _next;
    private int _buttons;
    private int _fixedCount;

    /// <summary>The key of the list item being written, which the fields added now carry.</summary>
    public UInt128? ItemKey { get; set; }

    /// <summary>The place in its keyed item of the item of a list without identity being written, which the states written now carry (<see cref="HtmlOutput.ItemPlace"/>).</summary>
    public string? ItemPlace { get; set; }

    public int Count => _controls.Count;

    /// <summary>Whether the fields added now are inert: written from a trace of a closed overlay, a post neither binds nor presses them.</summary>
    public bool Inert { get; set; }

    private int _plannedItems;

    /// <summary>Starts writing the item a plan learns a bound list's items from, whose fields the plan numbers as it writes them, a menu's of its context menu too (ENGINE-963).</summary>
    public void EnterPlannedItem() => _plannedItems++;

    public void LeavePlannedItem() => _plannedItems--;

    /// <summary>Whether the field at this index is inert (<see cref="Inert"/>).</summary>
    public bool IsInert(int index) => _inert[index];

    public Control this[int index] => _controls[index];

    /// <summary>
    /// Adds a control's field and gives back its structural id (<see cref="FieldIdentity"/>) when it has one: a field outside
    /// a bound list that no other field of its region already holds; numbered in write order otherwise. A field held by a
    /// control that has left the window no longer holds its id: the plan writes a content's cases one after the other, each
    /// built anew by its presenter in the place of the last (a template selector's), and only one of them is ever on a page (ENGINE-980).
    /// </summary>
    public int? Add(Control control, SlotField? slot = null, bool button = false, KeyBinding? key = null, uint command = 0, bool structural = true)
    {
        int? fixedId = null;
        if (structural && key is null && slot is null && _shape.Depth == 0 && _plannedItems == 0 && FieldIdentity.Of(control, _root) is { } candidate
            && Free((_view, _item, candidate, button), control))
        {
            fixedId = candidate;
            _taken[(_view, _item, candidate, button)] = control;
            _fixed[control] = candidate;
            _fixedCount++;
        }

        _controls.Add(control);
        _slots.Add(slot);
        _keys.Add(key);
        _contexts.Add(control.DataContext);
        _commands.Add((control as ICommandSource)?.Command);
        if (!button && _shape.Depth > 0 && _shape.First < 0)
        {
            _shape = _shape with { First = _next };
        }

        if (button && _shape.Depth > 0)
        {
            _shape = _shape with { Digest = ItemKeys.MixCommand(_shape.Digest, command) };
        }

        _tokens.Add((_view, _item, fixedId ?? (button ? _buttons++ : _next++), button, ItemKey, _shape.Depth > 0));
        _inert.Add(Inert);
        return fixedId;
    }

    private bool Free((int View, string? Item, int Id, bool Button) id, Control control) =>
        !_taken.TryGetValue(id, out var holder) || ReferenceEquals(holder, control)
        || (TopLevel.GetTopLevel(holder) is null && TopLevel.GetTopLevel(control) is not null);

    /// <summary>The choice node with the structural id its control's group field took.</summary>
    public ChoiceNode Fixing(Control control, ChoiceNode choice) => choice with { Fixed = FixedOf(control) };

    /// <summary>The structural id the control's field took, when it took one.</summary>
    public int? FixedOf(Control control) => _fixed.TryGetValue(control, out var id) ? id : null;

    /// <summary>Where the fields stand, for a write whose fields are dropped again (<see cref="Rewind"/>).</summary>
    public (int Count, int Next, int Buttons, RegionShape Shape, int Fixed) Mark() => (_controls.Count, _next, _buttons, _shape, _fixedCount);

    /// <summary>Drops the fields added since the mark, giving their numbers back.</summary>
    public void Rewind((int Count, int Next, int Buttons, RegionShape Shape, int Fixed) mark)
    {
        var dropped = _controls.Count - mark.Count;
        if (_fixed.Count > 0)
        {
            var kept = _controls.Take(mark.Count).ToHashSet();
            for (var index = mark.Count; index < _controls.Count; index++)
            {
                if (!kept.Contains(_controls[index]) && _fixed.Remove(_controls[index], out var id))
                {
                    _taken.Remove((_tokens[index].View, _tokens[index].Item, id, _tokens[index].Button));
                }
            }
        }

        _controls.RemoveRange(mark.Count, dropped);
        _contexts.RemoveRange(mark.Count, dropped);
        _slots.RemoveRange(mark.Count, dropped);
        _keys.RemoveRange(mark.Count, dropped);
        _commands.RemoveRange(mark.Count, dropped);
        _tokens.RemoveRange(mark.Count, dropped);
        _inert.RemoveRange(mark.Count, dropped);
        (_next, _buttons, _shape, _fixedCount) = (mark.Next, mark.Buttons, mark.Shape, mark.Fixed);
    }

    /// <summary>Whether the field at this index is a button, numbered apart from the fields and named only by a post's <c>_btn</c>.</summary>
    public bool IsButton(int index) => _tokens[index].Button;

    /// <summary>Notes a control written under another's field (a radio button under its group's), so a post gives it back its data context with the field's.</summary>
    public void Member(Control field, Control member) => _members[member] = (field, member.DataContext);

    /// <summary>
    /// Gives the field at this index, and the controls written under it, back the data context each was written with: a
    /// control written more than once (the items of a menu shared by every row of a list) keeps the last one, and a
    /// flyout's controls lose theirs when it closes, so a radio group's other members would bind nothing (ENGINE-886).
    /// </summary>
    public void Restore(int index)
    {
        Restore(_controls[index], _contexts[index]);
        foreach (var (member, (field, context)) in _members)
        {
            if (ReferenceEquals(field, _controls[index]))
            {
                Restore(member, context);
            }
        }
    }

    private static void Restore(Control control, object? context)
    {
        if (context is not null && !ReferenceEquals(control.DataContext, context))
        {
            control.SetValue(StyledElement.DataContextProperty, context, BindingPriority.Style);
        }
    }

    /// <summary>
    /// The command a post runs for the button at this index: its own, or the one it was written with when its binding no
    /// longer resolves (a binding through <c>$parent</c> in an item template of a flyout's content, which leaves the tree
    /// once written), as Avalonia runs it in the open flyout.
    /// </summary>
    public System.Windows.Input.ICommand? Command(int index) => (_controls[index] as ICommandSource)?.Command ?? _commands[index];

    /// <summary>The key binding of the control at this index whose command a post runs, when the button is one (<see cref="Writers.KeyBindingWriters"/>).</summary>
    public KeyBinding? Key(int index) => _keys[index];

    /// <summary>The field or command a slot writer wrote for the control at this index, when it is one.</summary>
    public SlotField? Slot(int index) => _slots[index];

    public bool Contains(Control control) => _controls.Contains(control);

    /// <summary>The view (and item, in a repeated view) the field at this index belongs to; the page's is slot <c>-1</c>.</summary>
    public ViewTarget Target(int index) => new(_tokens[index].View, _tokens[index].Item);

    public string Token(int index) => BareToken(index) + ItemKeys.Suffix(_tokens[index].Key);

    /// <summary>The field's token without its list item's key, the name a post without keys gives it.</summary>
    public string BareToken(int index) => PlanForms.Token(_tokens[index].View, _tokens[index].Id, _tokens[index].Item);

    /// <summary>Whether the field at this index was written in an item of a bound list, so its id moves with the list.</summary>
    public bool Listed(int index) => _tokens[index].Listed;

    /// <summary>The field's id in its region.</summary>
    public int Id(int index) => _tokens[index].Id;

    /// <summary>Starts a bound list, whose items count in the region's shape when they write a field or a button.</summary>
    public ListMark EnterList()
    {
        var mark = new ListMark(_shape.Digest, _next, _buttons);
        _shape = _shape with { Seen = true, Depth = _shape.Depth + 1 };
        return mark;
    }

    /// <summary>Starts an item of a bound list: its place in the shape, by its key when it has an identity.</summary>
    public void ListItem(UInt128? key) => _shape = _shape with { Digest = ItemKeys.Mix(_shape.Digest, key) };

    /// <summary>Ends a bound list; a list none of whose items wrote a field or a button leaves the shape as it was.</summary>
    public void LeaveList(ListMark mark) =>
        _shape = _shape with { Depth = _shape.Depth - 1, Digest = _next == mark.Fields && _buttons == mark.Buttons ? mark.Shape : _shape.Digest };

    /// <summary>The mark of the region's lists as they stand, empty when it wrote no bound list or no field, and notes it for a post.</summary>
    public string Shape()
    {
        if (!_shape.Seen || (_next == 0 && _buttons == 0 && _fixedCount == 0))
        {
            return string.Empty;
        }

        var mark = ItemKeys.ShapeText(_shape.Digest, _shape.First);
        _shapes[new ViewTarget(_view, _item)] = mark;
        return mark;
    }

    /// <summary>The mark of a region's lists, or nothing when it wrote none.</summary>
    public string? ShapeOf(ViewTarget target) => _shapes.GetValueOrDefault(target);

    /// <summary>Whether a posted token names the field at this index: with its key, or bare.</summary>
    public bool Named(int index, string? token) => token == Token(index) || token == BareToken(index);

    /// <summary>Starts numbering the fields of a view's region (one item's, in a repeated view) from 0.</summary>
    public void EnterView(int view, string? item = null, Control? root = null)
    {
        _outer.Push((_view, _item, _next, _buttons, ItemKey, _shape, _root, _fixedCount, _plannedItems));
        (_view, _item, _next, _buttons, ItemKey, _shape, _root, _fixedCount, _plannedItems) = (view, item, 0, 0, null, new RegionShape(ItemKeys.Basis, false, 0, -1), root, 0, 0);
    }

    public void LeaveView() => (_view, _item, _next, _buttons, ItemKey, _shape, _root, _fixedCount, _plannedItems) = _outer.Pop();

    public IEnumerator<Control> GetEnumerator() => _controls.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// A field or a command button a slot writer wrote for its control: how a post binds the field's value into its part, or
/// the command its button runs and the parameter it was written with.
/// </summary>
internal sealed record SlotField(Action<string?>? Bind, Func<System.Windows.Input.ICommand?>? Command = null, string? Parameter = null)
{
    /// <summary>Notes the values binding the field would overwrite and gives back what puts them back.</summary>
    public Func<Action>? Kept { get; init; }

    /// <summary>Whether the field is a composite, decoded only when a post names it as the field that changed, or names none.</summary>
    public bool Composite { get; init; }
}

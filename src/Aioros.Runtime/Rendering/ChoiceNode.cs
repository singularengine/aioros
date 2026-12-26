using System.Collections;
using System.Collections.Immutable;
using System.Text;

namespace Aioros.Runtime.Rendering;

public delegate bool ChoicePredicate(object? scope, int index, object? item);

public sealed record ChoiceMarkup(string Open, string SelectedOpen, string? Input, string Close)
{
    public byte[] OpenUtf8 { get; } = Encoding.UTF8.GetBytes(Open);

    public byte[] SelectedOpenUtf8 { get; } = Encoding.UTF8.GetBytes(SelectedOpen);

    public byte[]? InputUtf8 { get; } = Input is null ? null : Encoding.UTF8.GetBytes(Input);

    public byte[] CloseUtf8 { get; } = Encoding.UTF8.GetBytes(Close);

    /// <summary>The input is written in the selected item alone, as a hidden field naming its index (a tab's), not as a checked input in every item.</summary>
    public bool InputOnSelected { get; init; }
}

public sealed record ChoiceNode(ValueGetter? Items, ChoicePredicate IsSelected, ChoiceMarkup Markup, ImmutableArray<ImmutableArray<IPlanNode>> Bodies) : IPlanNode
{
    public SlotSpec? ItemsSource { get; init; }

    public SlotSpec? Selection { get; init; }

    public SlotSpec? Field { get; init; }

    /// <summary>The group field's structural id, given by the writer; numbered in write order when none.</summary>
    public int? Fixed { get; init; }

    /// <summary>What identifies an item of a bound list, whose key the names of the fields in it carry.</summary>
    public SlotSpec? ItemKey { get; init; }

    public ValueGetter? ItemKeyGetter { get; init; }

    /// <summary>Whether this is a bound list whose items count in its region's shape.</summary>
    public bool Listed { get; init; }

    /// <summary>Whether the list virtualizes its items, so a long one writes the window of them <see cref="ListWindows"/> gives.</summary>
    public bool Windowed { get; init; }

    /// <summary>Whether a windowed list's window grows to hold its selected item, as a data grid scrolls its current row into view (<see cref="ListWindows.Reaching"/>).</summary>
    public bool Grows { get; init; }

    /// <summary>The item's markup by position when its look depends on it (a <c>:nth-child</c> style): the first, a middle, the last and an only item, in that order; empty when every item has <see cref="ChoiceNode.Markup"/>.</summary>
    public ImmutableArray<ChoiceMarkup> Positions { get; init; } = [];

    /// <summary>The markup of the item at <paramref name="index"/> of <paramref name="count"/>.</summary>
    public ChoiceMarkup MarkupAt(int index, int count) =>
        index < Each.Length ? Each[index] : Positions.IsDefaultOrEmpty ? Markup : Positions[count == 1 ? 3 : index == 0 ? 0 : index == count - 1 ? 2 : 1];

    /// <summary>The markup of each of a fixed list's items, when they differ (a tab's own look, a disabled item); empty otherwise.</summary>
    public ImmutableArray<ChoiceMarkup> Each { get; init; } = [];

    /// <summary>Markup written after the items and before a windowed list's window and mark (a table's closing tags, which cannot hold them).</summary>
    public string? AfterItems
    {
        get;
        init
        {
            field = value;
            AfterItemsUtf8 = value is null ? null : Encoding.UTF8.GetBytes(value);
        }
    }

    private byte[]? AfterItemsUtf8 { get; init; }

    /// <summary>Which items' inputs are disabled (an item container's <c>IsEnabled</c> a style binds to its item), or null when none is.</summary>
    public ChoicePredicate? IsDisabled { get; init; }

    /// <summary>The description of <see cref="IsDisabled"/>, which a stored plan reads it back from.</summary>
    public SlotSpec? Disabled { get; init; }

    /// <summary>The groups of a grouped list's items (<see cref="ItemGroup"/>), read from the scope, whose header is written before each group's first item.</summary>
    public ValueGetter? Groups { get; init; }

    /// <summary>The description of <see cref="Groups"/>, which a stored plan reads it back from.</summary>
    public SlotSpec? GroupsSource { get; init; }

    /// <summary>A group's header, with <see cref="GroupKey"/> where its key's text goes and <see cref="GroupCount"/> where its count goes.</summary>
    public string? GroupHeader { get; init; }

    public const char GroupKey = '\u0001';

    public const char GroupCount = '\u0002';

    public void Write(ref HtmlOutput output, RenderScope scope)
    {
        var group = Markup.InputUtf8 is null ? -1 : output.ReserveField(Field, scope.Current, fixedId: Fixed);
        if (Items is null)
        {
            WriteFixed(ref output, scope, group);
            return;
        }

        if (Items(scope.Current) is not IEnumerable items || Bodies.IsEmpty)
        {
            WriteAfterItems(ref output);
            return;
        }

        var all = Windowed ? ListWindows.Listed(items) : Positions.IsDefaultOrEmpty ? null : items.Cast<object?>().ToList();
        var mark = Listed ? output.EnterList() : default;
        if (all is null)
        {
            var position = 0;
            foreach (var item in items)
            {
                WriteItem(ref output, scope, scope.With(item), group, (position++, 0), item, Bodies[0]);
            }
        }
        else
        {
            WriteAll(ref output, scope, group, all);
        }

        if (Listed)
        {
            output.LeaveList(mark);
        }

        if (!Windowed)
        {
            WriteAfterItems(ref output);
        }
    }

    private void WriteFixed(ref HtmlOutput output, RenderScope scope, int group)
    {
        for (var index = 0; index < Bodies.Length; index++)
        {
            WriteItem(ref output, scope, scope, group, (index, Bodies.Length), null, Bodies[index]);
        }

        WriteAfterItems(ref output);
    }

    private void WriteAfterItems(ref HtmlOutput output)
    {
        if (AfterItemsUtf8 is { } after)
        {
            output.WriteUtf8(after);
        }
    }

    /// <summary>Writes the items of a list counted ahead: every one, or the window of a virtualizing list and what follows it (<see cref="ListWindows"/>).</summary>
    private void WriteAll(ref HtmlOutput output, RenderScope scope, int group, IList all)
    {
        var written = !Windowed ? all.Count : Grows ? ListWindows.Reaching(all.Count, LastSelected(scope, all)) : ListWindows.Written(all.Count);
        var groups = GroupHeader is null ? null : Groups?.Invoke(scope.Current) as IReadOnlyList<ItemGroup>;
        var (shown, next) = (0, 0);
        for (var index = 0; index < written; index++)
        {
            for (; groups is not null && index == next && shown < groups.Count; shown++)
            {
                WriteHeader(ref output, groups[shown]);
                next += groups[shown].Count;
            }

            WriteItem(ref output, scope, scope.With(all[index]), group, (index, all.Count), all[index], Bodies[0]);
        }

        if (Windowed)
        {
            WriteAfterItems(ref output);
            output.WriteRaw(ListWindows.Tail(all.Count, written));
        }
    }

    private void WriteHeader(ref HtmlOutput output, ItemGroup group)
    {
        var header = GroupHeader.AsSpan();
        while (header.IndexOfAny(GroupKey, GroupCount) is var at and >= 0)
        {
            output.WriteRaw(header[..at]);
            if (header[at] == GroupKey)
            {
                output.WriteText(PlanValues.Format(group.Key));
            }
            else
            {
                output.WriteNumber(group.Count);
            }

            header = header[(at + 1)..];
        }

        output.WriteRaw(header);
    }

    private int LastSelected(RenderScope scope, IList all)
    {
        for (var index = all.Count - 1; index >= ListWindows.Written(all.Count); index--)
        {
            if (IsSelected(scope.Current, index, all[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private void WriteItem(ref HtmlOutput output, RenderScope outer, RenderScope inner, int group, (int Index, int Count) at, object? item, ImmutableArray<IPlanNode> body)
    {
        var index = at.Index;
        var markup = MarkupAt(index, at.Count);
        var selected = IsSelected(outer.Current, index, item);
        output.WriteUtf8(selected ? markup.SelectedOpenUtf8 : markup.OpenUtf8);
        if (markup.InputUtf8 is { } input && (selected || !markup.InputOnSelected))
        {
            output.WriteUtf8(input);
            output.WriteUtf8(" name=\"f"u8);
            output.WriteFieldId(group);
            output.WriteUtf8("\" value=\""u8);
            output.WriteNumber(index);
            output.WriteUtf8(selected && !markup.InputOnSelected ? "\" checked"u8 : "\""u8);
            output.WriteUtf8(IsDisabled?.Invoke(outer.Current, index, item) == true ? " disabled>"u8 : ">"u8);
        }

        var around = output.ItemKey;
        if (Listed)
        {
            output.ItemKey = ItemKeyGetter is { } key ? ItemKeys.Combine(around, key(item)) : around;
            output.ListItem(ItemKeyGetter is null ? null : output.ItemKey);
        }

        PlanValues.WriteAll(ref output, body.AsSpan(), inner);
        output.ItemKey = around;
        output.WriteUtf8(markup.CloseUtf8);
    }
}

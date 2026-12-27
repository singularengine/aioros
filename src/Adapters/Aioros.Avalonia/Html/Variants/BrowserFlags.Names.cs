using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Variants;

/// <summary>
/// The names a trace and the final write give the item containers of a list they each build again (the stand-in lists of
/// <see cref="Templating.ItemPositions"/>), so both meet a control of an item under the same name.
/// </summary>
internal sealed partial class BrowserFlags
{
    private readonly Dictionary<Control, string> _named = [];
    private readonly Dictionary<Control, string> _lists = [];

    /// <summary>
    /// Names a list's item container by its list, the list of items it is realized for (<paramref name="list"/>: the
    /// list's own, or a stand-in list of three or of one) and its index there, while a panel around is being written: an
    /// items control's container, or the element an <c>ItemsRepeater</c> realizes for the index, which it recycles for
    /// another item when a trace lays it out at another width.
    /// </summary>
    public void Name(Control items, Control container, string list, int index)
    {
        if (Framed)
        {
            _named[container] = string.Create(CultureInfo.InvariantCulture, $"{ListName(items)}/{list}{index}");
        }
    }

    /// <summary>
    /// Forgets the name of an element a repeater recycled while it was laid out for a trace (its item gone, it holds no
    /// data), so the looks it is written with there are matched with no item's.
    /// </summary>
    public void Unname(Control container) => _named.Remove(container);

    private string ListName(Control items)
    {
        if (Id(items) is string id)
        {
            return id;
        }

        ref var name = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(_lists, items, out _);
        return name ??= string.Create(CultureInfo.InvariantCulture, $"#{_lists.Count}");
    }

    /// <summary>
    /// What a control's looks are kept under: inside a named item container, the container's name and the type and index
    /// of each visual child down to the control; elsewhere the control itself.
    /// </summary>
    private object Id(Control control)
    {
        if (_named.Count == 0)
        {
            return control;
        }

        var path = new StringBuilder();
        for (Visual? visual = control; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is Control named && _named.TryGetValue(named, out var name))
            {
                return path.Insert(0, name).ToString();
            }

            var index = visual.GetVisualParent() is { } parent ? parent.GetVisualChildren().TakeWhile(child => !ReferenceEquals(child, visual)).Count() : 0;
            path.Insert(0, string.Create(CultureInfo.InvariantCulture, $"/{visual.GetType().Name}{index}"));
        }

        return control;
    }
}

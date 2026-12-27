using System.Collections;
using System.Collections.Specialized;
using Aioros.Runtime.Rendering;

namespace Aioros.Runtime.Slots;

/// <summary>
/// A list's selected item as Avalonia's <c>SelectingItemsControl</c> keeps it while its items change: when the collection is
/// reset, or the selected item is removed or replaced, its selection model clears the selection and the two-way binding
/// writes <c>null</c> back to the model at once, inside the code that changed the collection (ITEMS-345). A post the plan
/// binds runs that code with no list bound, so the plan follows the items while the post is bound and run. A data grid's
/// row (<c>row-item</c>) follows the collection view Avalonia's <c>DataGrid</c> keeps current with its selection: a reset
/// clears the selection, then the view's <c>ResetCurrencyValues</c> makes current the selected item if the view still
/// holds it, or else its first item, and the grid selects the current item, all inside the code that refreshed the view
/// (ITEMS-350).
/// </summary>
internal sealed class FollowedSelections : IDisposable
{
    private readonly INotifyCollectionChanged _items;
    private readonly object? _scope;
    private readonly ValueGetter _selected;
    private readonly Action<object?, object?> _select;
    private readonly bool _rows;

    private FollowedSelections(INotifyCollectionChanged items, object? scope, ValueGetter selected, Action<object?, object?> select, bool rows)
    {
        (_items, _scope, _selected, _select, _rows) = (items, scope, selected, select, rows);
        _items.CollectionChanged += Changed;
    }

    public static IDisposable? Of(SlotSpec field, object? scope, MemberPaths paths) =>
        field is { Kind: "choice-item" or "row-item", Path: { } path, Argument: { } items } && paths.Getter(items)(scope) is INotifyCollectionChanged and IEnumerable list
            ? new FollowedSelections((INotifyCollectionChanged)list, scope, paths.Getter(path), paths.Setter(path), field.Kind == "row-item")
            : null;

    public void Dispose() => _items.CollectionChanged -= Changed;

    private void Changed(object? sender, NotifyCollectionChangedEventArgs change)
    {
        if (change.Action is NotifyCollectionChangedAction.Add or NotifyCollectionChangedAction.Move || _selected(_scope) is not { } selected)
        {
            return;
        }

        var held = ((IEnumerable)_items).Cast<object?>().ToList();
        if (_rows && change.Action == NotifyCollectionChangedAction.Reset)
        {
            _select(_scope, null);
            if ((held.Contains(selected) ? selected : held.FirstOrDefault()) is { } current)
            {
                _select(_scope, current);
            }
        }
        else if (change.Action == NotifyCollectionChangedAction.Reset || !held.Contains(selected))
        {
            _select(_scope, null);
        }
    }
}

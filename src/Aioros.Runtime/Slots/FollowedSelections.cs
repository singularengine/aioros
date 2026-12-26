using System.Collections;
using System.Collections.Specialized;
using Aioros.Runtime.Rendering;

namespace Aioros.Runtime.Slots;

/// <summary>
/// A list's selected item as Avalonia's <c>SelectingItemsControl</c> keeps it while its items change: when the collection is
/// reset, or the selected item is removed or replaced, its selection model clears the selection and the two-way binding
/// writes <c>null</c> back to the model at once, inside the code that changed the collection (ITEMS-345). A post the plan
/// binds runs that code with no list bound, so the plan follows the items while the post is bound and run.
/// </summary>
internal sealed class FollowedSelections : IDisposable
{
    private readonly INotifyCollectionChanged _items;
    private readonly object? _scope;
    private readonly ValueGetter _selected;
    private readonly Action<object?, object?> _select;

    private FollowedSelections(INotifyCollectionChanged items, object? scope, ValueGetter selected, Action<object?, object?> select)
    {
        (_items, _scope, _selected, _select) = (items, scope, selected, select);
        _items.CollectionChanged += Changed;
    }

    public static IDisposable? Of(SlotSpec field, object? scope, MemberPaths paths) =>
        field is { Kind: "choice-item", Path: { } path, Argument: { } items } && paths.Getter(items)(scope) is INotifyCollectionChanged and IEnumerable list
            ? new FollowedSelections((INotifyCollectionChanged)list, scope, paths.Getter(path), paths.Setter(path))
            : null;

    public void Dispose() => _items.CollectionChanged -= Changed;

    private void Changed(object? sender, NotifyCollectionChangedEventArgs change)
    {
        if (change.Action is NotifyCollectionChangedAction.Add or NotifyCollectionChangedAction.Move || _selected(_scope) is not { } selected)
        {
            return;
        }

        if (change.Action == NotifyCollectionChangedAction.Reset || !((IEnumerable)_items).Cast<object?>().Contains(selected))
        {
            _select(_scope, null);
        }
    }
}

using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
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
/// (ITEMS-350). A grid whose list's owner raises the list and gives another instance builds a view of the new list and
/// selects nothing (<c>DataGrid.OnItemsSourcePropertyChanged</c>), so the row's path is written <c>null</c> (ITEMS-381). A list
/// box whose list's owner raises the list and gives another instance keeps its selected item when the new list holds it and
/// writes <c>null</c> otherwise, as the engine does (ITEMS-406).
/// </summary>
internal sealed class FollowedSelections : IDisposable
{
    private readonly object? _scope;
    private readonly ValueGetter _selected;
    private readonly Action<object?, object?> _select;
    private readonly bool _rows;
    private readonly ValueGetter _list;
    private readonly INotifyPropertyChanged? _owner;
    private readonly string _member;
    private object? _shown;

    private FollowedSelections(object? scope, (ValueGetter Selected, Action<object?, object?> Select, bool Rows) selection, (ValueGetter List, object? Owner, string Member) source)
    {
        (_scope, (_selected, _select, _rows), (_list, _, _member)) = (scope, selection, source);
        _owner = source.Owner as INotifyPropertyChanged;
        Watch(_list(scope));
        if (_owner is not null)
        {
            _owner.PropertyChanged += Raised;
        }
    }

    public static IDisposable? Of(SlotSpec field, object? scope, MemberPaths paths)
    {
        if (field is not { Kind: "choice-item" or "row-item", Path: { } path, Argument: { } items })
        {
            return null;
        }

        var list = paths.Getter(items);
        var rows = field.Kind == "row-item";
        var dot = items.LastIndexOf('.');
        var owner = dot < 0 ? scope : paths.Getter(items[..dot])(scope);
        return list(scope) is INotifyCollectionChanged || owner is INotifyPropertyChanged
            ? new FollowedSelections(scope, (paths.Getter(path), paths.Setter(path), rows), (list, owner, items[(dot + 1)..]))
            : null;
    }

    public void Dispose()
    {
        Watch(null);
        if (_owner is not null)
        {
            _owner.PropertyChanged -= Raised;
        }
    }

    private void Watch(object? list)
    {
        if (_shown is INotifyCollectionChanged before)
        {
            before.CollectionChanged -= Changed;
        }

        _shown = list;
        if (list is INotifyCollectionChanged after)
        {
            after.CollectionChanged += Changed;
        }
    }

    private void Raised(object? sender, PropertyChangedEventArgs change)
    {
        if ((!string.IsNullOrEmpty(change.PropertyName) && change.PropertyName != _member) || _list(_scope) is var list && ReferenceEquals(list, _shown))
        {
            return;
        }

        Watch(list);
        if (_rows || _selected(_scope) is not { } selected || list is not IEnumerable items || !items.Cast<object?>().Contains(selected))
        {
            _select(_scope, null);
        }
    }

    private void Changed(object? sender, NotifyCollectionChangedEventArgs change)
    {
        if (change.Action is NotifyCollectionChangedAction.Add or NotifyCollectionChangedAction.Move || _selected(_scope) is not { } selected)
        {
            return;
        }

        var held = ((IEnumerable)sender!).Cast<object?>().ToList();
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

using System.Collections;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Hosting.Incremental;

/// <summary>
/// Watches the controls of a kept window, but an element about to be swapped, while the swap is made and the request's
/// models are bound: whether any of them changed a property a write may read. A data context, a command for another
/// command, and a list for a new one holding equal items write nothing of their own; nor do the items a list control made
/// again for such a list, which are made from the same items. The slot an ancestor gives the swapped element (its content
/// or child) is the swap itself. Anything else, a text, a size or a place, means the rest of the page is written again.
/// </summary>
internal sealed class Changes
{
    private readonly List<AvaloniaObject> _watched;
    private readonly HashSet<AvaloniaObject> _holders;
    private readonly Dictionary<ItemsControl, HashSet<AvaloniaObject>> _items;
    private readonly HashSet<AvaloniaObject?> _changed = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<ItemsControl> _relisted = new(ReferenceEqualityComparer.Instance);

    public Changes(Window window, Control? swapped)
    {
        var inside = swapped is null ? [] : Within(swapped);
        _holders = swapped is null ? [] : new HashSet<AvaloniaObject>(swapped.GetVisualAncestors().Concat<AvaloniaObject>(swapped.GetLogicalAncestors().OfType<AvaloniaObject>()), ReferenceEqualityComparer.Instance);
        _watched = [.. Within(window).Where(element => !inside.Contains(element))];
        _items = _watched.OfType<ItemsControl>().ToDictionary(static items => items, Made);
        _watched.ForEach(element => element.PropertyChanged += Changed);
    }

    /// <summary>Stops watching and tells whether anything watched changed.</summary>
    public bool Stop()
    {
        _watched.ForEach(element => element.PropertyChanged -= Changed);
        return _changed.Any(sender => sender is null || !_relisted.Any(items => _items[items].Contains(sender)));
    }

    private void Changed(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == StyledElement.DataContextProperty || change.OldValue is ICommand && change.NewValue is ICommand)
        {
            return;
        }

        if (Equal(change.OldValue, change.NewValue))
        {
            if (sender is ItemsControl items)
            {
                _relisted.Add(items);
            }
        }
        else if (sender is null || !_holders.Contains(sender) || !Holds(change.Property))
        {
            _changed.Add(sender as AvaloniaObject);
        }
    }

    private static HashSet<AvaloniaObject> Within(Visual root) =>
        new(root.GetSelfAndVisualDescendants().Concat<AvaloniaObject>(root.GetSelfAndLogicalDescendants().OfType<AvaloniaObject>()), ReferenceEqualityComparer.Instance);

    /// <summary>The items a list control made (its containers) and everything in them.</summary>
    private static HashSet<AvaloniaObject> Made(ItemsControl items) =>
        new(items.GetRealizedContainers().SelectMany(Within), ReferenceEqualityComparer.Instance);

    private static bool Equal(object? before, object? after) =>
        before is IEnumerable old and not string && after is IEnumerable fresh and not string && old.Cast<object?>().SequenceEqual(fresh.Cast<object?>());

    private static bool Holds(AvaloniaProperty property) =>
        property == ContentControl.ContentProperty || property == Decorator.ChildProperty || property == ContentPresenter.ContentProperty || property == ContentPresenter.ChildProperty;
}

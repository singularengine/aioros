using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Hosting.Incremental;

/// <summary>
/// Watches the controls of a kept window, but an element about to be swapped, while the swap is made and the request's
/// models are bound: whether any of them changed a property a write may read. A data context, and a command for another
/// command, write nothing of their own; the slot an ancestor gives the swapped element (its content or child) is the swap
/// itself. Anything else, a text, a size or a place, means the rest of the page is written again.
/// </summary>
internal sealed class Changes
{
    private readonly List<AvaloniaObject> _watched;
    private readonly HashSet<AvaloniaObject> _holders;

    public Changes(Window window, Control? swapped)
    {
        var inside = swapped is null ? [] : new HashSet<AvaloniaObject>(swapped.GetSelfAndVisualDescendants().Concat<AvaloniaObject>(swapped.GetSelfAndLogicalDescendants().OfType<AvaloniaObject>()), ReferenceEqualityComparer.Instance);
        _holders = swapped is null ? [] : new HashSet<AvaloniaObject>(swapped.GetVisualAncestors().Concat<AvaloniaObject>(swapped.GetLogicalAncestors().OfType<AvaloniaObject>()), ReferenceEqualityComparer.Instance);
        _watched = [.. window.GetSelfAndVisualDescendants().Concat<AvaloniaObject>(window.GetSelfAndLogicalDescendants().OfType<AvaloniaObject>()).Distinct(ReferenceEqualityComparer.Instance).Cast<AvaloniaObject>().Where(element => !inside.Contains(element))];
        _watched.ForEach(element => element.PropertyChanged += Changed);
    }

    private bool _changed;

    /// <summary>Stops watching and tells whether anything watched changed.</summary>
    public bool Stop()
    {
        _watched.ForEach(element => element.PropertyChanged -= Changed);
        return _changed;
    }

    private void Changed(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (_changed || change.Property == StyledElement.DataContextProperty || change.OldValue is ICommand && change.NewValue is ICommand)
        {
            return;
        }

        _changed = sender is null || !_holders.Contains(sender) || !Holds(change.Property);
    }

    private static bool Holds(AvaloniaProperty property) =>
        property == ContentControl.ContentProperty || property == Decorator.ChildProperty || property == ContentPresenter.ContentProperty || property == ContentPresenter.ChildProperty;
}

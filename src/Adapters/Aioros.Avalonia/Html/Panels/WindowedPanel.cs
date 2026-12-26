using System.Collections.Specialized;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// The panel a virtualizing list is realized in to be written: the first items of the window the page writes
/// (<see cref="ListWindows"/>), stacked as Avalonia's <c>VirtualizingStackPanel</c> stacks them, and no others, so a list
/// of ten thousand items realizes and lays out only the ones the page writes, as the desktop realizes only those its
/// viewport shows.
/// </summary>
internal sealed class WindowedPanel(Orientation orientation, int window) : VirtualizingPanel
{
    private readonly List<Control> _realized = [];

    private int _window = window;

    /// <summary>The direction the panel stacks its items in, as the <c>VirtualizingStackPanel</c> it stands for.</summary>
    public Orientation Orientation => orientation;

    protected override Size MeasureOverride(Size availableSize)
    {
        Realize();
        var horizontal = orientation == Orientation.Horizontal;
        var room = horizontal ? availableSize.WithWidth(double.PositiveInfinity) : availableSize.WithHeight(double.PositiveInfinity);
        var (along, across) = (0.0, 0.0);
        foreach (var child in _realized)
        {
            child.Measure(room);
            along += horizontal ? child.DesiredSize.Width : child.DesiredSize.Height;
            across = Math.Max(across, horizontal ? child.DesiredSize.Height : child.DesiredSize.Width);
        }

        return horizontal ? new Size(along, across) : new Size(across, along);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var horizontal = orientation == Orientation.Horizontal;
        var at = 0.0;
        foreach (var child in _realized)
        {
            var length = horizontal ? child.DesiredSize.Width : child.DesiredSize.Height;
            child.Arrange(horizontal ? new Rect(at, 0, length, finalSize.Height) : new Rect(0, at, finalSize.Width, length));
            at += length;
        }

        return finalSize;
    }

    protected override Control? ScrollIntoView(int index) => ContainerFromIndex(index);

    protected override Control? ContainerFromIndex(int index) => index >= 0 && index < _realized.Count ? _realized[index] : null;

    protected override int IndexFromContainer(Control container) => _realized.IndexOf(container);

    protected override IEnumerable<Control>? GetRealizedContainers() => _realized;

    protected override IInputElement? GetControl(NavigationDirection direction, IInputElement? from, bool wrap) => null;

    protected override void OnItemsChanged(IReadOnlyList<object?> items, NotifyCollectionChangedEventArgs e) => Clear();

    /// <summary>Realizes the window the current flow writes (<see cref="ListWindows.Current"/>), again when it grew since the panel realized its own.</summary>
    public void Follow()
    {
        if (_window != ListWindows.Current)
        {
            _window = ListWindows.Current;
            Clear();
        }

        Realize();
    }

    private void Clear()
    {
        foreach (var container in _realized)
        {
            ItemContainerGenerator?.ClearItemContainer(container);
        }

        RemoveInternalChildRange(0, Children.Count);
        _realized.Clear();
        InvalidateMeasure();
    }

    private void Realize()
    {
        if (_realized.Count > 0 || ItemContainerGenerator is not { } generator)
        {
            return;
        }

        var items = Items;
        for (var index = 0; index < Math.Min(_window, items.Count); index++)
        {
            var item = items[index];
            var container = generator.NeedsContainer(item, index, out var recycleKey) ? generator.CreateContainer(item, index, recycleKey) : (Control)item!;
            generator.PrepareItemContainer(container, item, index);
            AddInternalChild(container);
            generator.ItemContainerPrepared(container, item, index);
            _realized.Add(container);
        }
    }
}

/// <summary>
/// The panel a virtualizing list's items are realized in for its writer, which remembers the list virtualized: a stack of
/// every item, or a <see cref="WindowedPanel"/> of its window for a list box longer than <see cref="ListWindows.First"/>,
/// and for any other list box whose items' looks do not count their places (a table's rows, a style naming
/// <c>:nth-child</c>), whatever it holds when it is first realized, so a list a command fills after the post realized it
/// empty still realizes only its window (ITEMS-164).
/// </summary>
internal sealed class RealizedItems(Orientation orientation, bool windowed) : ITemplate<Panel?>
{
    /// <summary>Whether the list's items are realized in a window.</summary>
    public bool Windowed => windowed;

    public Panel? Build() => windowed ? new WindowedPanel(orientation, ListWindows.Current) : new StackPanel { Orientation = orientation };

    object? global::Avalonia.Styling.ITemplate.Build() => Build();
}

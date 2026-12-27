using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>A hall of works a list picks, as the lab's Atrium brings the picked work into view.</summary>
public sealed partial class Hall : ObservableObject
{
    public IReadOnlyList<string> Works { get; } = [.. Enumerable.Range(0, 8).Select(static index => "w" + index)];

    [ObservableProperty]
    private int _picked;

    [RelayCommand]
    private void PickLast() => Picked = Works.Count - 1;
}

/// <summary>A layout of the app's own placing a repeater's items in two columns 40 px tall, as the lab's Patchwork lays its quilt out.</summary>
public sealed class TwoColumns : global::Avalonia.Layout.VirtualizingLayout
{
    protected override global::Avalonia.Size MeasureOverride(global::Avalonia.Layout.VirtualizingLayoutContext context, global::Avalonia.Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 300 : availableSize.Width;
        for (var index = 0; index < context.ItemCount; index++)
        {
            context.GetOrCreateElementAt(index).Measure(new global::Avalonia.Size(width / 2, 40));
        }

        return new global::Avalonia.Size(width, (context.ItemCount + 1) / 2 * 40);
    }

    protected override global::Avalonia.Size ArrangeOverride(global::Avalonia.Layout.VirtualizingLayoutContext context, global::Avalonia.Size finalSize)
    {
        for (var index = 0; index < context.ItemCount; index++)
        {
            context.GetOrCreateElementAt(index).Arrange(new global::Avalonia.Rect(index % 2 * finalSize.Width / 2, index / 2 * 40, finalSize.Width / 2, 40));
        }

        return finalSize;
    }
}

public sealed class NarrowFault : global::Avalonia.Controls.Panel
{
    protected override global::Avalonia.Size MeasureOverride(global::Avalonia.Size availableSize) =>
        availableSize.Width < 700 ? throw new InvalidOperationException("narrower than 700") : base.MeasureOverride(availableSize);
}

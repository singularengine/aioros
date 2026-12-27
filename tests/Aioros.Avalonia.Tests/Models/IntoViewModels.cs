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

public sealed partial class GameShelf : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private static readonly (string Name, int Most)[] Games = [("Wingspan", 5), ("Azul", 4), ("Codenames", 8), ("Carcassonne", 5), ("Patchwork", 2), ("Terraforming Mars", 5), ("Dixit", 8), ("Ticket to Ride", 5), ("Cascadia", 4), ("Root", 4), ("The Crew", 5), ("Hanabi", 5)];

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial string Search { get; set; } = "";

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial IReadOnlyList<string> Shown { get; private set; } = [.. Games.Select(game => game.Name)];

    public IReadOnlyList<string> Choices { get; } = ["Any players", "Five or more"];

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial int Pick { get; set; }

    partial void OnSearchChanged(string value) => Refresh();

    partial void OnPickChanged(int value) => Refresh();

    private void Refresh() => Shown = [.. Games.Where(game => game.Name.Contains(Search, StringComparison.OrdinalIgnoreCase) && (Pick == 0 || game.Most >= 5)).Select(game => game.Name)];
}

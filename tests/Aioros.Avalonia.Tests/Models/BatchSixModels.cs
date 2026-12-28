using CommunityToolkit.Mvvm.ComponentModel;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class Sketch : ObservableObject
{
    [ObservableProperty]
    public partial double Zoom { get; set; } = 1.25;
}

public sealed partial class Pigeons : ObservableObject
{
    public Pigeons()
    {
        Birds = new global::Avalonia.Collections.DataGridCollectionView(new List<CellarWine> { new("Ruby", "North", "Young"), new("Ash", "North", "Old"), new("Bev", "South", "Young") });
        Birds.GroupDescriptions.Add(new global::Avalonia.Collections.DataGridPathGroupDescription(nameof(CellarWine.Country)));
    }

    public global::Avalonia.Collections.DataGridCollectionView Birds { get; }

    [ObservableProperty]
    public partial int Pressed { get; set; }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Press() => Pressed++;
}

public sealed partial class RinkSession : ObservableObject
{
    [ObservableProperty]
    public partial int Booked { get; set; } = 3;

    public double Sweep => 270.0 * Booked / 10;
}

public sealed partial class Rinks : ObservableObject
{
    public IReadOnlyList<RinkSession> Sessions { get; } = [new(), new() { Booked = 8 }];

    [ObservableProperty]
    public partial int SessionIndex { get; set; }
}

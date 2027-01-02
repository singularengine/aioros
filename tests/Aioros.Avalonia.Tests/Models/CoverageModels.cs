using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed class Billboard(Poster featured, params Poster[] posters)
{
    public Poster Featured { get; } = featured;

    public ImmutableArray<Poster> Items { get; } = [.. posters];
}

public sealed partial class Atlas : ObservableObject
{
    public ImmutableArray<AtlasRow> Rows { get; } =
    [
        new("Peru", "Americas", 1285), new("Chile", "Americas", 756), new("Japan", "Asia", 378), new("Kenya", "Africa", 580), new("Spain", "Europe", 506),
    ];

    [ObservableProperty]
    public partial bool Metric { get; set; }
}

public sealed record AtlasRow(string Name, string Region, int Area);

public sealed partial class ChoiceRows : ObservableObject
{
    public ImmutableArray<Pot> Rows { get; } = [new(), new()];

    [ObservableProperty]
    public partial bool Red { get; set; }

    [RelayCommand]
    private static void Water(Pot pot) => pot.Dose += 50;
}

public sealed partial class Pot : ObservableObject
{
    [ObservableProperty]
    public partial decimal Dose { get; set; } = 250;
}

public sealed partial class Nursery : ObservableObject
{
    private readonly ImmutableArray<string> _all = ["Bertie", "Sid", "Basil"];

    public Nursery() => Picked = _all[1];

    public IReadOnlyList<string> Shown => [.. _all.Where(plant => !Thirsty || plant != "Sid")];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Shown))]
    public partial bool Thirsty { get; set; }

    [ObservableProperty]
    public partial string? Picked { get; set; }

    [RelayCommand]
    private void Filter() => Thirsty = true;

    [RelayCommand]
    private void Refresh() => OnPropertyChanged(nameof(Shown));
}

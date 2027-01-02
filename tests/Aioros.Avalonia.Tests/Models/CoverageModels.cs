using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;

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
    public ImmutableArray<Choices> Rows { get; } = [new(), new()];

    [ObservableProperty]
    public partial bool Red { get; set; }
}

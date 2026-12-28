using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class Grading : ObservableObject
{
    private readonly List<Finisher> _all = [new("Cara", 1), new("Abe", 2), new("Bo", 3)];

    public Grading() => Selected = _all[1];

    public IReadOnlyList<string> Groups { get; } = ["Everyone", "Podium"];

    public IReadOnlyList<Finisher> Shown => [.. _all.Where(finisher => Group == 0 || finisher.Place <= 2)];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Shown))]
    public partial int Group { get; set; }

    [ObservableProperty]
    public partial Finisher? Selected { get; set; }

    [RelayCommand]
    private void Refresh() => OnPropertyChanged(nameof(Shown));
}

public sealed partial class Winds : ObservableObject
{
    [ObservableProperty]
    public partial double Speed { get; set; } = 12;
}

public enum Wind
{
    West,
    East,
}

public enum Gust
{
    Calm,
    Strong,
}

public sealed partial class Weather : ObservableObject
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SetWindCommand))]
    public partial Wind Wind { get; set; }

    [ObservableProperty]
    public partial Gust Gust { get; set; }

    [RelayCommand(CanExecute = nameof(CanSetWind))]
    private void SetWind(Wind wind) => Wind = wind;

    private bool CanSetWind(Wind wind) => wind != Wind;

    [RelayCommand]
    private void SetGust(Gust gust) => Gust = gust;
}

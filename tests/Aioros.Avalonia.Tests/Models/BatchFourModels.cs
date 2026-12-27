using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class NoticeDesk(Notice lead) : ObservableObject
{
    [ObservableProperty]
    public partial Notice Lead { get; set; } = lead;

    public List<string> Dismissed { get; } = [];

    [RelayCommand]
    private void Dismiss(Notice notice) => Dismissed.Add(notice.Text);
}

public sealed record Finisher(string Name, int Place);

public sealed partial class Finishers : ObservableObject
{
    private readonly List<Finisher> _all = [new("Cara", 1), new("Abe", 2), new("Bo", 3)];

    public IReadOnlyList<Finisher> Shown => [.. _all];

    [ObservableProperty]
    public partial Finisher? Selected { get; set; }

    [RelayCommand]
    private void Add()
    {
        _all.Add(new Finisher("Dee", _all.Count + 1));
        OnPropertyChanged(nameof(Shown));
    }

    public int Notes { get; private set; }

    [RelayCommand]
    private void Note() => Notes++;
}

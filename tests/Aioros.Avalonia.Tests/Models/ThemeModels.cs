using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class ThemeChoice : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLight), nameof(IsDark))]
    public partial string Theme { get; set; } = "light";

    public bool IsLight => Theme == "light";

    public bool IsDark => Theme == "dark";

    public List<string> Calls { get; } = [];

    [RelayCommand]
    private void UseTheme(string theme)
    {
        Calls.Add(theme);
        Theme = theme;
    }
}

public sealed class Episode(double progress)
{
    public double Progress { get; } = progress;
}

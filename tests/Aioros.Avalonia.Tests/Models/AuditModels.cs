using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class Download(string label) : ObservableObject
{
    public string Label { get; } = label;

    public int Downloads { get; private set; }

    public static Download First { get; } = new("Download");

    public static Download Other { get; } = new("Downloaded · 42 MB");

    [RelayCommand]
    private void Start() => Downloads++;
}

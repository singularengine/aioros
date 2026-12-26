using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class Gesturing : ObservableObject
{
    public List<string> Log { get; } = [];

    [ObservableProperty]
    private bool _removed;

    [ObservableProperty]
    private string _synced = "Synced never";

    [ObservableProperty]
    private int _repeats;

    [RelayCommand]
    private void Repeat() => Repeats++;

    public async Task RefreshAsync()
    {
        await Task.Yield();
        Synced = "Synced now";
        Log.Add("refreshed");
    }
}

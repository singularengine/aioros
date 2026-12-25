using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed record Track(string Id, string Name, bool Fixed = false);

public sealed partial class Handling : ObservableObject
{
    public List<string> Log { get; } = [];

    [ObservableProperty]
    private bool _pinned;

    [ObservableProperty]
    private IReadOnlyList<Track> _tracks = [new("a", "Alpha"), new("b", "Beta", Fixed: true), new("c", "Gamma")];

    public int Pressed { get; private set; }

    [RelayCommand]
    private void Move((string Id, int Index) move)
    {
        var moved = Tracks.Single(track => track.Id == move.Id);
        var rest = Tracks.Where(track => track != moved).ToList();
        rest.Insert(move.Index, moved);
        Tracks = rest;
        Log.Add($"moved {move.Id} {move.Index}");
    }

    [RelayCommand]
    private void Press() => Pressed++;

    [RelayCommand]
    private void Archive() => Log.Add("archived");

    [RelayCommand]
    private void Pin() => Log.Add($"pin {Pinned}");
}

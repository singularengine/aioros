using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class GameBoard : ObservableObject
{
    [ObservableProperty]
    public partial bool IsOver { get; set; }

    [ObservableProperty]
    public partial object? Winner { get; set; }

    [ObservableProperty]
    public partial string Note { get; set; } = "draw?";

    [ObservableProperty]
    public partial decimal? Clock { get; set; } = 5;

    public System.Collections.Immutable.ImmutableList<string> Moves { get; private set; } = [];

    public static GameBoard Playing => new();

    public static GameBoard Over => new() { IsOver = true, Winner = "white" };

    public static GameBoard Counted => new() { Winner = 1 };

    [RelayCommand]
    private void Play(string square) => Moves = Moves.Add(square);

    [RelayCommand]
    private void Resign() => IsOver = true;
}

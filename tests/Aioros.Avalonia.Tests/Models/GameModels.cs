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

public sealed partial class GameSeat : ObservableObject
{
    [ObservableProperty]
    public partial bool Muted { get; set; }

    [ObservableProperty]
    public partial object? Badge { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; } = "north";

    [ObservableProperty]
    public partial object? Marker { get; set; }

    [ObservableProperty]
    public partial bool Hints { get; set; }

    [ObservableProperty]
    public partial bool Locked { get; set; }

    [ObservableProperty]
    public partial bool Paused { get; set; }

    [ObservableProperty]
    public partial bool Black { get; set; }

    [ObservableProperty]
    public partial bool Clockless { get; set; }

    [ObservableProperty]
    public partial bool Silent { get; set; }

    [ObservableProperty]
    public partial bool Collapsed { get; set; }

    [ObservableProperty]
    public partial decimal? Clock { get; set; } = 5;

    public System.Collections.Immutable.ImmutableList<string> Moves { get; private set; } = [];

    public static GameSeat Fresh => new();

    public static GameSeat Taken => new() { Muted = true, Badge = "gold", Name = "true", Marker = 0, Hints = true, Locked = true, Paused = true, Black = true, Clockless = true, Silent = true, Collapsed = true, Clock = 0 };

    public static GameSeat Counted => new() { Badge = 1, Marker = "east", Clock = null };

    public string State => string.Join(',', ((object?[])[Muted, Badge, Name, Marker, Hints, Locked, Paused, Black, Clockless, Silent, Collapsed, Clock]).Select(Typed).Append(string.Join('+', Moves)));

    private static string Typed(object? value) => value is null ? "null" : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{value.GetType().Name}:{value}");

    [RelayCommand]
    private void Play(string square) => Moves = Moves.Add(square);
}

public sealed class Toaster : global::Avalonia.Controls.Control
{
    public int Shown { get; set; }
}

public sealed record Note(int Id, string Text, string Who);

public sealed partial class Conversation : ObservableObject
{
    public System.Collections.ObjectModel.ObservableCollection<Note> Notes { get; } = [new(1, "Fog is just a cloud", "Juno"), new(2, "Rain later", "Tavi Ren")];

    public Note? Replied { get; private set; }

    public string? Pinged { get; private set; }

    [RelayCommand]
    private void Reply(Note note) => Replied = note;

    [RelayCommand]
    private void Ping(string value) => Pinged = value;
}

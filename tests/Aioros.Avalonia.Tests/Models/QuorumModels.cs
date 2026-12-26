using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>The lab's Quorum on election night: parties, calls, a winner and a count the model gives, some of them not yet.</summary>
public sealed class Night
{
    public List<PartyTally> Parties { get; init; } = [new("Harbour Party", "#1FA2A6", 3, 0.412), new("Commons", "#E4572E", 1, 0.247)];

    public int Declared { get; init; } = 4;

    public List<string> Calls { get; init; } = [];

    public string? Winner { get; init; }

    public PartyTally? Lead { get; init; }

    public int? Count { get; init; }

    public Task<string?> Note { get; init; } = Task.FromResult<string?>(null);

    public Task<Night> Feed => Task.FromResult(this);

    public static Night Early => new();

    public static Night Late => new()
    {
        Parties = [new("Harbour Party", "#1FA2A6", 31, 0.405), new("Commons", "#E4572E", 15, 0.251), new("Meridian League", "#8E6CEF", 5, 0.118)],
        Declared = 51,
        Calls = ["Commons holds district 60", "Greenway holds district 55"],
        Winner = "Harbour Party wins a majority",
        Lead = new("Harbour Party", "#1FA2A6", 31, 0.405),
        Count = 92,
        Note = Task.FromResult<string?>("Turnout 71%"),
    };
}

public sealed record PartyTally(string Name, string Color, int Seats, double Vote);

/// <summary>The seats and the majority, constants the page reads through <c>x:Static</c>.</summary>
public static class Tallies
{
    public const int Total = 61;

    public const double Majority = 31.5;

    public static Uri Home { get; } = new("https://aioros.dev/");
}

/// <summary>A party's hex color as a brush, as Quorum's <c>Paint.Brush</c> gives one.</summary>
public static class Paints
{
    public static IValueConverter Brush { get; } = new FuncValueConverter<string, IBrush>(static hex => new SolidColorBrush(Color.Parse(hex ?? "#2A3140")));
}

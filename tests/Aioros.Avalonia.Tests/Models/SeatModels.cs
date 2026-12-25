using Avalonia;
using Avalonia.Controls.Primitives;

namespace Aioros.Avalonia.Tests.Models;

public sealed class Seat : TemplatedControl
{
    public static readonly StyledProperty<string> LetterProperty = AvaloniaProperty.Register<Seat, string>(nameof(Letter), string.Empty);

    public string Letter
    {
        get => GetValue(LetterProperty);
        set => SetValue(LetterProperty, value);
    }
}

public sealed class SeatChoice(string letter, bool isFree)
{
    public string Letter { get; } = letter;

    public bool IsFree { get; } = isFree;
}

public sealed class SeatMap(bool firstFree = true)
{
    public IReadOnlyList<SeatChoice> Seats { get; } = [new("A", firstFree), new("B", !firstFree)];
}

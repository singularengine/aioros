using Aioros.Pages;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>A form over an item not chosen yet, as Aioros.Cosmo's dashboard viewer over its viewed row.</summary>
public sealed class Viewer
{
    public string Name { get; set; } = "Ada";

    public bool Open { get; set; }

    public Viewer? Viewing { get; set; }
}

/// <summary>
/// A page's model created from its loader's data for every request, whose count, open state, note and shelf
/// the page keeps across posts; it tells <paramref name="heard"/> what its commands saw, and its shelf takes
/// only a number under <paramref name="shelves"/>, as an index into a list that shrank.
/// </summary>
public sealed partial class KeptTally(int generation, Action<string>? heard = null, int shelves = 10)
{
    private int _shelf;

    public int Generation { get; } = generation;

    public int Count { get; set; }

    public bool IsOpen { get; set; }

    public string Note { get; set; } = string.Empty;

    public int Shelf
    {
        get => _shelf;
        set => _shelf = value < shelves ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Add()
    {
        heard?.Invoke("add");
        Count++;
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Open() => IsOpen = true;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Check() => heard?.Invoke(Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/" + Note);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Shelve() => Shelf = 5;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Write()
    {
        Count++;
        Note = string.Concat(Enumerable.Range(0, 400).Select(static _ => Guid.NewGuid().ToString("N")));
    }
}

/// <summary>A cross-section whose offset's hook builds the line a path draws, as the lab's Strata builds its profile.</summary>
public sealed partial class SectionLine : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private int _offset;

    public int Offset
    {
        get => _offset;
        set
        {
            if (SetProperty(ref _offset, value))
            {
                Line = Build(value);
                OnPropertyChanged(nameof(Line));
            }
        }
    }

    public global::Avalonia.Media.Geometry Line { get; private set; } = Build(0);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Nudge() => Offset++;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Step() => Offset++;

    private static global::Avalonia.Media.StreamGeometry Build(int offset)
    {
        var line = new global::Avalonia.Media.StreamGeometry();
        using (var context = line.Open())
        {
            context.BeginFigure(new global::Avalonia.Point(0, offset), false);
            context.LineTo(new global::Avalonia.Point(40, offset));
            context.EndFigure(false);
        }

        return line;
    }
}

/// <summary>A desk that books the commission picked, if any, as the lab's Quire books one in.</summary>
public sealed class BookingDesk
{
    public Commission? Current { get; set; }

    public bool HasCurrent => Current is not null;

    public IReadOnlyList<string> Cloths { get; } = ["Linen", "Buckram", "Silk"];
}

/// <summary>A commission's cloth, job ref and note, which a booking desk's fields edit.</summary>
public sealed class Commission
{
    public string Cloth { get; set; } = "Linen";

    public string Ref { get; set; } = "QR-1234";

    public string Note { get; set; } = "Rush";
}

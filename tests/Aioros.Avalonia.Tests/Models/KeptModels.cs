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
/// A page's model created from its loader's data for every request, whose count, open state, note, shelf and picked
/// numbers the page keeps across posts; it tells <paramref name="heard"/> what its commands saw, and its shelf takes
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

    public HashSet<int> Picked { get; set; } = [];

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
        Note = new string('n', 5000);
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Fill()
    {
        Count++;
        Picked = [.. Enumerable.Range(0, KeptValues.MaxItems + 1)];
    }
}

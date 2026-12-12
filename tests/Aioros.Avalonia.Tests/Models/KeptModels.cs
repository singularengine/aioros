namespace Aioros.Avalonia.Tests.Models;

/// <summary>A form over an item not chosen yet, as Aioros.Cosmo's dashboard viewer over its viewed row.</summary>
public sealed class Viewer
{
    public string Name { get; set; } = "Ada";

    public bool Open { get; set; }

    public Viewer? Viewing { get; set; }
}

/// <summary>
/// A page's model created from its loader's data for every request, whose count, open state and note the page keeps
/// across posts; it tells <paramref name="heard"/> what its commands saw.
/// </summary>
public sealed partial class KeptTally(int generation, Action<string>? heard = null)
{
    public int Generation { get; } = generation;

    public int Count { get; set; }

    public bool IsOpen { get; set; }

    public string Note { get; set; } = string.Empty;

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
}

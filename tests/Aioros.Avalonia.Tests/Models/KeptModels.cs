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

/// <summary>An option of a dish, created with its name, as the lab's Tally builds them for the dish being customized.</summary>
public sealed partial class DishOption(string name) : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public string Name { get; } = name;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial bool IsOn { get; set; }
}

/// <summary>A register whose chosen dish's hook builds the dish's options, as the lab's Tally does, counting the hook's runs.</summary>
public sealed partial class DishCustomizer : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private string _customizingId = string.Empty;

    public string CustomizingId
    {
        get => _customizingId;
        set
        {
            if (SetProperty(ref _customizingId, value))
            {
                Hooks++;
                Options.Clear();
                foreach (var name in value.Length == 0 ? [] : (string[])["Spicy", "Extra"])
                {
                    Options.Add(new DishOption(name));
                }
            }
        }
    }

    public System.Collections.ObjectModel.ObservableCollection<DishOption> Options { get; } = [];

    public int Hooks { get; private set; }

    public int Count { get; set; }

    public void Hold(string id) => _customizingId = id;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Customize() => CustomizingId = "soup";

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Turn() => Options[1].IsOn = true;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Add() => Count++;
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

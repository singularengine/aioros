using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class Kin : ObservableObject
{
    private static readonly Dictionary<string, string[]> Families = new(StringComparer.Ordinal)
    {
        ["Ezra"] = ["Thomas", "Clara"],
        ["Thomas"] = ["Maya"],
        ["Clara"] = [],
        ["Maya"] = [],
    };

    private bool _loaded;

    public Kin(string name)
    {
        Name = name;
        if (Families.GetValueOrDefault(name) is { Length: > 0 })
        {
            Children.Add(new Kin());
        }
    }

    private Kin() => Name = "Loading…";

    public string Name { get; }

    public ObservableCollection<Kin> Children { get; } = [];

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    partial void OnIsExpandedChanged(bool value)
    {
        if (!value || _loaded)
        {
            return;
        }

        _loaded = true;
        var names = Families[Name];
        Children.Clear();
        foreach (var name in names)
        {
            Children.Add(new Kin(name));
        }
    }
}

public sealed partial class Lineage : ObservableObject
{
    public ObservableCollection<Kin> Roots { get; } = [new("Ezra")];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Picked))]
    public partial Kin? Selected { get; set; }

    public string Picked => "picked " + (Selected?.Name ?? "nobody");
}

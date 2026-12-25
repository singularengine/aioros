using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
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

    private readonly KinLoads? _loads;
    private bool _loaded;

    public Kin(string name, KinLoads? loads = null)
    {
        Name = name;
        _loads = loads;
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

    [SuppressMessage("Usage", "VSTHRD100", Justification = "The lab's Kinship loads a node's children from an async void OnIsExpandedChanged, which the post's answer waits for.")]
    [SuppressMessage("Major Bug", "S3168", Justification = "The lab's Kinship loads a node's children from an async void OnIsExpandedChanged, which the post's answer waits for.")]
    async partial void OnIsExpandedChanged(bool value)
    {
        if (!value || _loaded)
        {
            return;
        }

        _loaded = true;
        if (_loads is { } loads)
        {
            loads.Started.TrySetResult(Aioros.Runtime.Rendering.PostClock.Current);
            await loads.Gate.ConfigureAwait(true);
        }

        Fill(Families[Name]);
    }

    private void Fill(string[] names)
    {
        Children.Clear();
        foreach (var name in names)
        {
            Children.Add(new Kin(name, _loads));
        }
    }
}

public sealed partial class Lineage : ObservableObject
{
    public Lineage(KinLoads? loads = null) => Roots = [new("Ezra", loads)];

    public ObservableCollection<Kin> Roots { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Picked))]
    public partial Kin? Selected { get; set; }

    public string Picked => "picked " + (Selected?.Name ?? "nobody");
}

public sealed record KinLoads(TaskCompletionSource<Aioros.Runtime.Rendering.PostTimers?> Started, Task Gate);

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class Disclosure : ObservableObject
{
    [ObservableProperty]
    public partial bool ShowExtra { get; set; }

    [ObservableProperty]
    public partial string Extra { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool Danger { get; set; }
}

public sealed partial class LookupForm : ObservableObject
{
    [ObservableProperty]
    public partial bool ShowName { get; set; } = true;

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool Agreed { get; set; }

    public int Saves { get; private set; }

    [RelayCommand]
    private void Save() => Saves++;
}

public sealed partial class Basket : ObservableObject
{
    [ObservableProperty]
    public partial string Note { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool Gift { get; set; }

    public System.Collections.ObjectModel.ObservableCollection<string> Lines { get; } = ["apples", "pears"];

    [RelayCommand]
    private void Add() => Lines.Add(Note);
}

public sealed partial class Parity : ObservableObject
{
    [ObservableProperty]
    public partial string Note { get; set; } = "pears";

    [ObservableProperty]
    public partial bool Gift { get; set; }

    [ObservableProperty]
    public partial bool Open { get; set; }

    public System.Collections.ObjectModel.ObservableCollection<string> Lines { get; } = ["apples", "pears"];

    public string State => $"{Note}|{Gift}|{Open}|{string.Join(',', Lines)}";

    [RelayCommand]
    private void Add()
    {
        Lines.Add(Note);
        Open = !Open;
    }
}

/// <summary>A control that records, when attached, the culture, the visitor and the post scope of the flow attaching it, as a page's code-behind reading the current user or a localized resource does.</summary>
public sealed class AmbientProbe : global::Avalonia.Controls.Control
{
    public static AsyncLocal<string?> Visitor { get; } = new();

    public static System.Collections.Concurrent.ConcurrentQueue<(string Culture, string? Visitor, bool Scoped)> Seen { get; } = new();

    protected override void OnAttachedToVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Seen.Enqueue((System.Globalization.CultureInfo.CurrentUICulture.Name, Visitor.Value, Aioros.Runtime.Rendering.PostScope.Current is not null));
    }
}

public sealed partial class PickRow(string name) : ObservableObject
{
    public string Name { get; } = name;

    [ObservableProperty]
    public partial bool IsPicked { get; set; }

    [RelayCommand]
    private void Drop() => IsPicked = false;
}

public sealed partial class PickTable : ObservableObject
{
    [ObservableProperty]
    public partial bool AllPicked { get; set; }

    [ObservableProperty]
    public partial string Note { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowRows { get; set; } = true;

    public System.Collections.ObjectModel.ObservableCollection<PickRow> Rows { get; } = [new("Ada"), new("Grace"), new("Linus")];
}

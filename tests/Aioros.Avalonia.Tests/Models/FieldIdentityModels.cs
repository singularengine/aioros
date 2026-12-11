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

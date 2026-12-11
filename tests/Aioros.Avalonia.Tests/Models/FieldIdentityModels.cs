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

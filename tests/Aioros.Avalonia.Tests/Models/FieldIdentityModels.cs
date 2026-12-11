using CommunityToolkit.Mvvm.ComponentModel;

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

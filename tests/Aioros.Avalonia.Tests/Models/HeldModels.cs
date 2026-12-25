using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class CheckIn : ObservableObject
{
    [ObservableProperty]
    public partial string? Name { get; set; }

    [ObservableProperty]
    public partial decimal? Weight { get; set; } = 68m;

    [ObservableProperty]
    public partial bool Consent { get; set; }

    [ObservableProperty]
    public partial string? Email { get; set; }

    [ObservableProperty]
    public partial string? Note { get; set; }

    [ObservableProperty]
    public partial string? Phone { get; set; }

    [ObservableProperty]
    public partial bool Submitted { get; set; }

    [RelayCommand]
    private void Submit() => Submitted = true;

    [RelayCommand]
    private void Edit() => Submitted = false;
}

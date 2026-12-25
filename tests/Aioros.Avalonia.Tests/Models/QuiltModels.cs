using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed record QuiltPatch(int Index, int Turn);

public sealed partial class Quilt : ObservableObject
{
    public ObservableCollection<QuiltPatch> Patches { get; } = [new(0, 0), new(1, 0), new(2, 0)];

    [ObservableProperty]
    public partial string Status { get; set; } = "Tap a patch.";

    [RelayCommand]
    private void Turn(QuiltPatch patch)
    {
        Patches[patch.Index] = patch with { Turn = patch.Turn + 90 };
        Status = $"Patch {patch.Index} turned";
    }
}

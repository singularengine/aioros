using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Notices;

public sealed partial class Board : ObservableObject
{
    [ObservableProperty]
    public partial string Message { get; set; } = "Ready";

    public ObservableCollection<string> Toasts { get; } = [];

    [RelayCommand]
    private void Toast() => Toasts.Add("Event has been created");

    [RelayCommand]
    private void Save() => Message = "Saved";
}

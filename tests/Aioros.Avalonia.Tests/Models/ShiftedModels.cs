using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>A list box of notes above a tile, as the lab's Forge keeps its sheet's fields in a list box above what its handlers change.</summary>
public sealed partial class Shifting
{
    public ObservableCollection<string> Notes { get; } = ["first"];

    public void Note() => Notes.Insert(0, "added");

    [RelayCommand]
    private void Take()
    {
        if (Notes.Count > 0)
        {
            Notes.RemoveAt(0);
        }
    }
}

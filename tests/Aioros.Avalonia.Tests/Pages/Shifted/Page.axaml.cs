using Aioros.Avalonia.Tests.Models;
using Avalonia.Controls;
using Avalonia.Input;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class ShiftedPage : UserControl
{
    public ShiftedPage() => InitializeComponent();

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        Tile.Classes.Add("lit");
        ((Shifting)DataContext!).Note();
    }
}

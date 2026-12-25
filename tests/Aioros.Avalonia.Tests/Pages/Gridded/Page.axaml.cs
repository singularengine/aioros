using Aioros.Avalonia.Tests.Models;
using Avalonia.Controls;
using Avalonia.Input;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class GriddedPage : UserControl
{
    public GriddedPage() => InitializeComponent();

    private GridShelf Model => (GridShelf)DataContext!;

    private void OnCurrentCellChanged(object? sender, EventArgs e) =>
        Current.Text = $"{Editable.CurrentColumn?.Header} {Editable.SelectedIndex}";

    private void OnCellEditEnded(object? sender, DataGridCellEditEndedEventArgs e) => Model.Log += "ended " + e.Column.Header + ";";

    private void OnJump(object? sender, TappedEventArgs e)
    {
        Lengthy.SelectedIndex = 45;
        Lengthy.CurrentColumn = Lengthy.Columns[1];
        Lengthy.ScrollIntoView(Lengthy.SelectedItem, Lengthy.CurrentColumn);
    }
}

using Avalonia.Controls;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class SnappedIntoViewPage : UserControl
{
    public SnappedIntoViewPage() => InitializeComponent();

    private void OnPicked(object? sender, SelectionChangedEventArgs e)
    {
        if (e.RemovedItems.Count > 0 && Works.ContainerFromIndex(Thumbs.SelectedIndex) is { } work)
        {
            work.BringIntoView();
        }
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class ScrolledPage : UserControl
{
    public ScrolledPage() => InitializeComponent();

    private void OnHoursLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is ScrollViewer hours && hours == Hours)
        {
            hours.Offset = new Vector(0, 700);
        }
    }
}

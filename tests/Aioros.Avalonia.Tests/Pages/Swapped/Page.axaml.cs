using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class SwappedPage : UserControl
{
    public SwappedPage() => InitializeComponent();

    private void OnSwap(object? sender, RoutedEventArgs e)
    {
        var app = Application.Current!;
        app.RequestedThemeVariant = app.ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
        Swap.Content = app.ActualThemeVariant == ThemeVariant.Dark ? "Light theme" : "Dark theme";
    }
}

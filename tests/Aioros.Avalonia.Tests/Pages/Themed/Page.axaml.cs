using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class ThemedPage : UserControl
{
    public ThemedPage() => InitializeComponent();

    private void OnThemeToggled(object? sender, RoutedEventArgs e) =>
        Application.Current!.RequestedThemeVariant = Light.IsChecked == true ? ThemeVariant.Light : ThemeVariant.Dark;
}

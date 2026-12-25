using Aioros.Avalonia.Tests.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class ThemedPage : UserControl
{
    public ThemedPage() => InitializeComponent();

    private void OnThemeToggled(object? sender, RoutedEventArgs e)
    {
        ((Handling)DataContext!).Log.Add(Light.IsChecked == true ? "light" : "dark");
        Application.Current!.RequestedThemeVariant = Light.IsChecked == true ? ThemeVariant.Light : ThemeVariant.Dark;
    }
}

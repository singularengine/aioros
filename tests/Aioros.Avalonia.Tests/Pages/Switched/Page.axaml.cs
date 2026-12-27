using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class SwitchedPage : UserControl
{
    public SwitchedPage() => InitializeComponent();

    private void OnThemeToggled(object? sender, RoutedEventArgs e)
    {
        if (IsInitialized && sender is ToggleSwitch toggle && Application.Current is { } app)
        {
            app.RequestedThemeVariant = toggle.IsChecked == true ? ThemeVariant.Dark : ThemeVariant.Light;
        }
    }
}

using Aioros.Avalonia.Tests.Models;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class ScopedPage : UserControl
{
    public ScopedPage() => InitializeComponent();

    private void OnNight(object? sender, RoutedEventArgs e) => Scope.RequestedThemeVariant = ThemeVariant.Dark;

    private void OnIdle(object? sender, RoutedEventArgs e) => ((Handling)DataContext!).Log.Add("idle");
}

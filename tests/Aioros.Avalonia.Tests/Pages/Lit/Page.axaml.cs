using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class LitPage : UserControl
{
    public LitPage() => InitializeComponent();

    private void OnLights(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            var dark = top.ActualThemeVariant != ThemeVariant.Dark;
            top.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            Lights.Content = dark ? "Lights on" : "Lights off";
        }
    }

    private void OnIdle(object? sender, RoutedEventArgs e)
    {
        if (DataContext is Models.Handling model)
        {
            model.Log.Add("dock");
        }

        Top.Children.Remove(Lights);
        Bottom.Children.Add(Lights);
    }

    private void OnDarkChanged(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            top.RequestedThemeVariant = Dark.IsChecked == true ? ThemeVariant.Dark : ThemeVariant.Light;
        }
    }
}

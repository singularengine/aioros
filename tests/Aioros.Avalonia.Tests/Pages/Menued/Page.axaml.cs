using Aioros.Avalonia.Tests.Models;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class MenuedPage : UserControl
{
    public MenuedPage()
    {
        InitializeComponent();
        Archive.AddHandler(MenuItem.ClickEvent, (_, e) => ((Handling)DataContext!).Log.Add($"seen {e.Handled}"), handledEventsToo: true);
    }

    private void OnArchive(object? sender, RoutedEventArgs e) => ((Handling)DataContext!).Log.Add("archive clicked");

    private void OnClear(object? sender, RoutedEventArgs e) => ((Handling)DataContext!).Log.Add("cleared");

    private void OnGlance(object? sender, RoutedEventArgs e)
    {
        var log = ((Handling)DataContext!).Log;
        var glance = new Window { Content = new TextBlock { Text = "Glance" } };
        glance.Closed += (_, _) => log.Add("closed");
        glance.Show();
        log.Add("opened");
    }
}

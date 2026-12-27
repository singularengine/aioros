using Aioros.Avalonia.Tests.Models;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class ToggledPage : UserControl
{
    public ToggledPage() => InitializeComponent();

    private void OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton toggle)
        {
            ((Handling)DataContext!).Log.Add($"{toggle.Name} {toggle.IsChecked}");
        }
    }
}

using Aioros.Avalonia.Tests.Models;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class TitledPage : UserControl
{
    public TitledPage() => InitializeComponent();

    private void OnTuesday(object? sender, RoutedEventArgs e) => ((Booking)DataContext!).Day = "Tuesday";
}

using System.Globalization;
using Aioros.Avalonia.Tests.Models;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class BubblingPage : UserControl
{
    public BubblingPage() => InitializeComponent();

    private void Note(string handler, RoutedEventArgs e) => ((Handling)DataContext!).Log.Add($"{handler} {(e.Source as Control)?.Name ?? e.Source?.GetType().Name}");

    private void OnOuterTapped(object? sender, TappedEventArgs e) =>
        Note(string.Create(CultureInfo.InvariantCulture, $"outer {e.GetPosition(Outer).X},{e.GetPosition(Outer).Y}"), e);

    private void OnInnerTapped(object? sender, TappedEventArgs e) =>
        Note(string.Create(CultureInfo.InvariantCulture, $"inner {e.GetPosition(Inner).X},{e.GetPosition(Inner).Y}"), e);

    private void OnFieldTapped(object? sender, TappedEventArgs e) => Note("field", e);

    private void OnKeyUp(object? sender, KeyEventArgs e) => Note($"keyup {e.Key}", e);
}

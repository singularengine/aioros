using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aioros.Avalonia.Tests.Models;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class GesturedPage : UserControl
{
    public GesturedPage()
    {
        InitializeComponent();
        Line.SwipeGesture += OnSwipe;
        Bare.SwipeGesture += OnSwipe;
        Tile.AddHandler(InputElement.RightTappedEvent, (_, e) => Note($"right {SourceName(e)}"));
    }

    private Gesturing Model => (Gesturing)DataContext!;

    private void Note(string line) => Model.Log.Add(line);

    private static string? SourceName(RoutedEventArgs e) => (e.Source as Control)?.Name;

    private void OnHolding(object? sender, HoldingRoutedEventArgs e) =>
        Note(string.Create(CultureInfo.InvariantCulture, $"holding {e.HoldingState} {e.Position.X},{e.Position.Y} {e.PointerType} {SourceName(e)}"));

    private void OnTapped(object? sender, TappedEventArgs e) => Note($"tapped {SourceName(e)}");

    private void OnSwipe(object? sender, SwipeGestureEventArgs e)
    {
        Note(string.Create(CultureInfo.InvariantCulture, $"swipe {(sender as Control)?.Name} {e.Id} {e.Delta.X},{e.Delta.Y}"));
        if (sender is Border line)
        {
            var shift = line.RenderTransform as TranslateTransform ?? new TranslateTransform();
            shift.X = Math.Min(0, shift.X - e.Delta.X);
            line.RenderTransform = shift;
        }
    }

    private void OnSwiped(object? sender, SwipeGestureEndedEventArgs e)
    {
        Note(string.Create(CultureInfo.InvariantCulture, $"swiped {e.Id} {e.Velocity.X},{e.Velocity.Y}"));
        if (sender is Border line && line.RenderTransform is TranslateTransform shift)
        {
            Model.Removed = shift.X <= -110;
            shift.X = 0;
        }
    }

    [SuppressMessage("Usage", "VSTHRD100", Justification = "Avalonia's event handlers are async void, as Tally's refresh handler is.")]
    [SuppressMessage("Usage", "S3168", Justification = "Avalonia's event handlers are async void, as Tally's refresh handler is.")]
    private async void OnRefresh(object? sender, RefreshRequestedEventArgs e)
    {
        var deferral = e.GetDeferral();
        Note("refresh");
        await Model.RefreshAsync();
        deferral.Complete();
    }
}

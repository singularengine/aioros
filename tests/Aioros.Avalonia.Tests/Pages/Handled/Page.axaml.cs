using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aioros.Avalonia.Tests.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class HandledPage : UserControl
{
    public HandledPage()
    {
        InitializeComponent();
        Hover.ContextRequested += OnContext;
        AddHandler(DragDrop.DragEnterEvent, (_, e) => Note($"enter {Id(Row(e))} {Point(e.GetPosition(Row(e) ?? (Visual)this))} {e.DragEffects} {e.DataTransfer.TryGetText()}"));
        AddHandler(DragDrop.DragOverEvent, (_, e) => Note($"over {Id(Row(e))} {Point(e.GetPosition(Row(e) ?? (Visual)this))} {e.DragEffects} {e.Source?.GetType().Name}"));
        AddHandler(DragDrop.DragLeaveEvent, (_, e) => Note($"leave {Id(Row(e))}"));
        AddHandler(DragDrop.DropEvent, OnDrop);
        Loaded += (_, _) => Section.EffectiveViewportChanged += OnViewport;
    }

    private Handling Model => (Handling)DataContext!;

    private void Note(string line) => Model.Log.Add(line);

    private static string Point(Point point) => string.Create(CultureInfo.InvariantCulture, $"{point.X},{point.Y}");

    private void OnViewport(object? sender, EffectiveViewportChangedEventArgs e)
    {
        var viewport = e.EffectiveViewport;
        Note(string.Create(CultureInfo.InvariantCulture, $"viewport {viewport.X},{viewport.Y},{viewport.Width},{viewport.Height}"));
        if (viewport.Bottom > 0 && viewport.Top < Section.Bounds.Height)
        {
            Section.Classes.Add("shown");
            Section.EffectiveViewportChanged -= OnViewport;
        }
    }

    private void OnEntered(object? sender, PointerEventArgs e) => Note($"entered {Point(e.GetPosition(Hover))} {e.KeyModifiers} {e.Pointer.Type}");

    private void OnExited(object? sender, PointerEventArgs e) => Note($"exited {Point(e.GetPosition(Hover))} {e.KeyModifiers} {e.Pointer.Type}");

    private void OnTapped(object? sender, TappedEventArgs e) => Note($"tapped {Point(e.GetPosition(Hover))} {e.KeyModifiers} {e.Pointer.Type}");

    private void OnDoubleTapped(object? sender, TappedEventArgs e) => Note($"double {Point(e.GetPosition(Hover))} {e.KeyModifiers} {e.Pointer.Type}");

    private void OnContext(object? sender, ContextRequestedEventArgs e) => Note(e.TryGetPosition(Hover, out var point) ? $"context {Point(point)}" : "context none");

    private void OnKeyUp(object? sender, KeyEventArgs e) => Note($"keyup {e.Key} {e.PhysicalKey} {e.KeySymbol ?? "-"} {e.KeyModifiers}");

    [SuppressMessage("Usage", "VSTHRD100", Justification = "Avalonia's event handlers are async void, as an app's drag handler is.")]
    [SuppressMessage("Usage", "S3168", Justification = "Avalonia's event handlers are async void, as an app's drag handler is.")]
    private async void OnGrip(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control { DataContext: Track track })
        {
            return;
        }

        Note($"pressed {track.Id} {e.GetCurrentPoint(null).Properties.IsLeftButtonPressed}");
        if (track.Fixed)
        {
            return;
        }

        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateText(track.Id));
        var effect = await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Move);
        Note($"dragged {effect}");
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var row = Row(e);
        Note($"drop {Id(row)} {Point(e.GetPosition(row ?? (Visual)this))} {e.DragEffects} {e.DataTransfer.TryGetText()}");
        if (row is { DataContext: Track target } && e.DataTransfer.TryGetText() is { } id)
        {
            e.DragEffects = DragDropEffects.Move;
            Model.MoveCommand.Execute((id, Model.Tracks.ToList().IndexOf(target)));
        }
    }

    private static string Id(Border? row) => (row?.DataContext as Track)?.Id ?? "-";

    private static Border? Row(DragEventArgs e) =>
        (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Border>().FirstOrDefault(border => border.Classes.Contains("row"));
}

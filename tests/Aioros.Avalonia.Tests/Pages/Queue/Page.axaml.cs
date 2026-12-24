using System.Diagnostics.CodeAnalysis;
using Aioros.Avalonia.Tests.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class QueuePage : UserControl
{
    public QueuePage()
    {
        InitializeComponent();
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    [SuppressMessage("Usage", "VSTHRD100", Justification = "Avalonia's event handlers are async void, as an app's drag handler is.")]
    [SuppressMessage("Usage", "S3168", Justification = "Avalonia's event handlers are async void, as an app's drag handler is.")]
    private static async void OnGrip(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control { DataContext: Track track })
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.CreateText(track.Id));
            await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Move);
        }
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var row = (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Border>().FirstOrDefault(border => border.Classes.Contains("row"));
        if (row is { DataContext: Track target } && e.DataTransfer.TryGetText() is { } id && DataContext is Handling model)
        {
            model.MoveCommand.Execute((id, model.Tracks.ToList().IndexOf(target)));
        }
    }
}

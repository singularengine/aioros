using System.Diagnostics.CodeAnalysis;
using Aioros.Avalonia.Tests.Models;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class CopyingPage : UserControl
{
    public CopyingPage() => InitializeComponent();

    [SuppressMessage("Usage", "VSTHRD100", Justification = "Avalonia's event handlers are async void, as the lab's Relay copies an address.")]
    [SuppressMessage("Usage", "S3168", Justification = "Avalonia's event handlers are async void, as the lab's Relay copies an address.")]
    private async void OnCopy(object? sender, RoutedEventArgs e)
    {
        await TopLevel.GetTopLevel(this)!.Clipboard!.SetTextAsync("relay-7@mail.test");
        ((Handling)DataContext!).Log.Add("copied");
    }

    private void OnNote(object? sender, RoutedEventArgs e) => ((Handling)DataContext!).Log.Add("noted");
}

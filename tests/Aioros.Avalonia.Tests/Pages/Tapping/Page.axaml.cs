using Avalonia.Controls;
using Avalonia.Input;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class TappingPage : UserControl
{
    public TappingPage() => InitializeComponent();

    private void OnTapped(object? sender, TappedEventArgs e) => Pad.Classes.Add("on");
}

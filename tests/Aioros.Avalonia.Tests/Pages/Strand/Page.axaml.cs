using Avalonia;
using Avalonia.Controls;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class StrandPage : UserControl
{
    public StrandPage() => InitializeComponent();

    private void OnBasesScrolled(object? sender, ScrollChangedEventArgs e) => Gutter.Offset = new Vector(0, Bases.Offset.Y);
}

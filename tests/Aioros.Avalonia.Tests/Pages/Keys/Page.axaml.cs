using Avalonia.Controls;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class KeysPage : UserControl
{
    public KeysPage()
    {
        InitializeComponent();
        Pad.Loaded += (_, _) => Pad.Focus();
    }
}

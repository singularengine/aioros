using Avalonia.Controls;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class ChatPage : UserControl
{
    public ChatPage()
    {
        InitializeComponent();
        Composer.Loaded += (_, _) => Composer.Focus();
        Scroller.Loaded += (_, _) => Scroller.ScrollToEnd();
    }
}

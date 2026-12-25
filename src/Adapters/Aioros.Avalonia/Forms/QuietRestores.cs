using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// Puts back the values a post carries sealed without raising the change events the page's code handles: the restored
/// value is where the visitor left the field, which the desktop never changed, so its handler must not run for it. While
/// a restore runs, a class handler (which Avalonia runs before the handlers of the page) marks the change events handled,
/// so a handler from XAML or <c>+=</c> runs once per real change, as on the desktop (ENGINE-583).
/// </summary>
internal static class QuietRestores
{
    private static int _quiet;

    private static bool _registered;

    public static void While(Action restore)
    {
        Register();
        _quiet++;
        try
        {
            restore();
        }
        finally
        {
            _quiet--;
        }
    }

    private static void Register()
    {
        if (_registered)
        {
            return;
        }

        _registered = true;
        ToggleButton.IsCheckedChangedEvent.AddClassHandler<ToggleButton>(static (_, e) => Quiet(e));
        RangeBase.ValueChangedEvent.AddClassHandler<RangeBase>(static (_, e) => Quiet(e));
        SelectingItemsControl.SelectionChangedEvent.AddClassHandler<SelectingItemsControl>(static (_, e) => Quiet(e));
        TextBox.TextChangedEvent.AddClassHandler<TextBox>(static (_, e) => Quiet(e));
    }

    private static void Quiet(RoutedEventArgs e)
    {
        if (_quiet > 0)
        {
            e.Handled = true;
        }
    }
}

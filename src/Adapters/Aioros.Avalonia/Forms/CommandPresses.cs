using Aioros.Avalonia.Commands;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Html;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// Presses a button or a menu item a post names as Avalonia's click does: its <c>Click</c> is raised, then its command
/// runs unless a handler handled the click; the windows the app's code opens meanwhile are closed (<see cref="StrayWindows"/>).
/// </summary>
internal static class CommandPresses
{
    public static Task PressAsync(FormFields fields, int pressed, ICommandSource button)
    {
        using var stray = StrayWindows.Closing();
        if (button is MenuItem { Command: null } toggle)
        {
            Toggle(fields, toggle);
            return Task.CompletedTask;
        }

        var click = new RoutedEventArgs(Button.ClickEvent);
        var culture = PageCultures.Mark();
        (button as Button)?.RaiseEvent(click);
        var running = click.Handled ? Task.CompletedTask : AwaitedCommands.RunAsync(fields.Command(pressed), button.CommandParameter).AsTask();
        Dispatcher.UIThread.RunJobs();
        PageCultures.NoteSince(culture);
        return running;
    }

    /// <summary>
    /// Clicks a toggle menu item as Avalonia's item does: a check box item flips, a radio item is checked and the other
    /// radio items of its group (its group name, or its parent without one) are unchecked; then its <c>Click</c> is raised,
    /// which is all a press of an item that only the app's <c>Click</c> handler acts on does.
    /// </summary>
    private static void Toggle(FormFields fields, MenuItem toggle)
    {
        if (toggle.ToggleType == MenuItemToggleType.Radio)
        {
            var group = Enumerable.Range(0, fields.Count).Select(index => fields[index]).OfType<MenuItem>()
                .Where(item => item != toggle && item.ToggleType == MenuItemToggleType.Radio
                    && (string.IsNullOrEmpty(toggle.GroupName) ? item.Parent == toggle.Parent : item.GroupName == toggle.GroupName));
            foreach (var item in group)
            {
                item.SetCurrentValue(MenuItem.IsCheckedProperty, false);
            }
        }

        if (toggle.ToggleType != MenuItemToggleType.None)
        {
            toggle.SetCurrentValue(MenuItem.IsCheckedProperty, toggle.ToggleType == MenuItemToggleType.Radio || !toggle.IsChecked);
        }

        toggle.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }
}

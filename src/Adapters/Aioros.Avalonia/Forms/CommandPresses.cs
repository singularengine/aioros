using Aioros.Avalonia.Commands;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Html;
using Aioros.Runtime.Rendering;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// Presses a button or a menu item a post names as Avalonia's click does: a toggle flips first (<c>ToggleButton.OnClick</c>),
/// then its <c>Click</c> is raised, then its command
/// runs unless a handler handled the click; the windows the app's code opens meanwhile are closed (<see cref="StrayWindows"/>).
/// </summary>
internal static class CommandPresses
{
    public static Task PressAsync(FormFields fields, int pressed, ICommandSource button)
    {
        using var stray = StrayWindows.Closing();
        var culture = PageCultures.Mark();
        var running = button is MenuItem item ? ClickAsync(fields, item, fields.Command(pressed)) : ButtonAsync(button, fields.Command(pressed));
        Dispatcher.UIThread.RunJobs();
        PageCultures.NoteSince(culture);
        return running;
    }

    private static Task ButtonAsync(ICommandSource button, ICommand? command)
    {
        var click = new RoutedEventArgs(Button.ClickEvent);
        if (button is RadioButton radio)
        {
            radio.SetCurrentValue(global::Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty, true);
        }
        else if (button is global::Avalonia.Controls.Primitives.ToggleButton toggle && !BrowserFlipped(toggle))
        {
            toggle.SetCurrentValue(global::Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty, toggle.IsChecked switch { true => toggle.IsThreeState ? null : false, null => false, false => true });
        }

        if (button is Button pressed)
        {
            using (PageClock.Running(pressed))
            {
                pressed.RaiseEvent(click);
            }
        }

        return click.Handled ? Task.CompletedTask : AwaitedCommands.RunAsync(command, button.CommandParameter).AsTask();
    }

    /// <summary>
    /// Whether the browser flipped the toggle before its press was posted: a check box of its own state, written as the
    /// browser's check box, whose field the post carries as the click left it (BUTTONS-337).
    /// </summary>
    private static bool BrowserFlipped(global::Avalonia.Controls.Primitives.ToggleButton toggle) =>
        toggle is CheckBox && !Plans.LocalBindings.HasBinding(toggle, global::Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty);

    /// <summary>
    /// Clicks a menu item as Avalonia's menu does (<c>DefaultMenuInteractionHandler.Click</c>): a toggle item without
    /// sub-items flips first, then <c>Click</c> is raised, and the item's own class handler runs its command unless a
    /// handler handled the click, before the handlers that take handled clicks too. The command runs through a stand-in
    /// for the time of the click, so the post awaits it as it awaits a button's.
    /// </summary>
    private static Task ClickAsync(FormFields fields, MenuItem item, ICommand? command)
    {
        if (item.ItemCount == 0)
        {
            Toggle(fields, item);
        }

        var awaited = new Awaited(command);
        using (command is null ? null : item.SetValue(MenuItem.CommandProperty, awaited, BindingPriority.Animation))
        {
            using (Events.HandledEvents.Calls(item, Events.HandledEvents.Clicked) ? PageClock.Running(item) : null)
            {
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            }
        }

        return awaited.Running;
    }

    /// <summary>
    /// Flips a toggle menu item as Avalonia's menu does before it raises the click: a check box item flips, a radio item is
    /// checked and the other radio items of its group (its group name, or its parent without one) are unchecked.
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
    }

    private sealed class Awaited(ICommand? command) : ICommand
    {
        public Task Running { get; private set; } = Task.CompletedTask;

        public event EventHandler? CanExecuteChanged
        {
            add
            {
                if (command is not null)
                {
                    command.CanExecuteChanged += value;
                }
            }

            remove
            {
                if (command is not null)
                {
                    command.CanExecuteChanged -= value;
                }
            }
        }

        public bool CanExecute(object? parameter) => command?.CanExecute(parameter) ?? false;

        public void Execute(object? parameter) => Running = AwaitedCommands.RunAsync(command, parameter).AsTask();
    }
}

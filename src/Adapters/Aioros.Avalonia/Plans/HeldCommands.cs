using System.Globalization;
using System.Text;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// A command bound on an object a written control holds that is not drawn, such as an app's own <c>Behavior&lt;T&gt;</c>
/// (the lab's Helpdesk <c>SendOnCtrlEnterBehavior</c>): its value reaches the page only through what the object's code
/// does with it on the control, so the plan sets no command and one that cannot execute above its binding, as a tracing
/// JIT's guard checks that a trace holds for another value, and follows it when the control and its parts are left as they
/// were. What its handlers do with the command on input is the build's to report (<c>AIOROS066</c>).
/// </summary>
internal static class HeldCommands
{
    public static bool Inert(Control holder, AvaloniaObject target, AvaloniaProperty property)
    {
        if (target is Visual || property.IsReadOnly || !typeof(ICommand).IsAssignableFrom(property.PropertyType) || !Html.Variants.LibraryValues.FromLibrary(target.GetType()))
        {
            return false;
        }

        var before = Snapshot(holder);
        foreach (var probe in new ICommand?[] { null, Never.Instance })
        {
            string during;
            using (LocalBindings.Override(target, property, probe))
            {
                Dispatcher.UIThread.RunJobs();
                during = Snapshot(holder);
            }

            if (!string.Equals(during, before, StringComparison.Ordinal))
            {
                return false;
            }
        }

        Dispatcher.UIThread.RunJobs();
        return string.Equals(Snapshot(holder), before, StringComparison.Ordinal);
    }

    private static string Snapshot(Control holder)
    {
        var text = new StringBuilder();
        foreach (var control in holder.GetVisualDescendants().OfType<Control>().Prepend(holder))
        {
            text.Append(control.GetType().Name).Append('[').AppendJoin(' ', control.Classes).Append(']');
            foreach (var property in AvaloniaPropertyRegistry.Instance.GetRegistered(control).Concat(AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(control.GetType())))
            {
                text.Append(property.Name).Append('=').Append(Convert.ToString(control.GetValue(property), CultureInfo.InvariantCulture)).Append(';');
            }

            text.Append('\n');
        }

        return text.ToString();
    }

    private sealed class Never : ICommand
    {
        public static Never Instance { get; } = new();

        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => false;

        public void Execute(object? parameter)
        {
        }
    }
}

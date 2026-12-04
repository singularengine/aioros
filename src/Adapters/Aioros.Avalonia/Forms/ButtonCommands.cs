using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Core;

namespace Aioros.Avalonia.Forms;

/// <summary>What a written button is bound to run, which counts in its list's shape so a press of another button at the same token is stale (ENGINE-434).</summary>
internal static class ButtonCommands
{
    public static uint Mark(Control control) =>
        Property(control) is { } command && LocalBindings.Of(control, command) is IDescription { Description: { } description }
            ? ItemKeys.CommandMark(description)
            : 0;

    private static StyledProperty<System.Windows.Input.ICommand?>? Property(Control control) => control switch
    {
        Button => Button.CommandProperty,
        MenuItem => MenuItem.CommandProperty,
        SplitButton => SplitButton.CommandProperty,
        _ => null,
    };
}

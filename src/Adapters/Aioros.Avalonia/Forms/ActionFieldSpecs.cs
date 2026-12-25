using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Html.Templating;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.LogicalTree;

namespace Aioros.Avalonia.Forms;

/// <summary>The fields of what a post runs rather than binds: a button's command and its parameter, and a drop target's command and keys.</summary>
internal static class ActionFieldSpecs
{
    public static SlotSpec? Command(PlanRecorder plan, Button button) =>
        Command(plan, button, (Button.CommandProperty, Button.CommandParameterProperty), button.Command, button.CommandParameter);

    /// <summary>
    /// A menu item's command, as a button's (<see cref="Command(PlanRecorder, Button)"/>); nothing for an item without one,
    /// for a toggle item, which flips before its command runs, and for an item whose <c>Click</c> the page's code handles,
    /// whose press the engine answers as Avalonia's menu clicks it.
    /// </summary>
    public static SlotSpec? Command(PlanRecorder plan, MenuItem item) =>
        (item.Command is null && !LocalBindings.HasBinding(item, MenuItem.CommandProperty)) || item.ToggleType != MenuItemToggleType.None || Events.HandledEvents.Calls(item, Events.HandledEvents.Clicked)
            ? null
            : Command(plan, item, (MenuItem.CommandProperty, MenuItem.CommandParameterProperty), item.Command, item.CommandParameter);

    private static SlotSpec? Command(PlanRecorder plan, Control control, (AvaloniaProperty Command, AvaloniaProperty Parameter) properties, object? set, object? parameter)
    {
        var command = CommandPaths.Of(plan, control, properties.Command);
        if (command is null && (set is not null || LocalBindings.HasBinding(control, properties.Command)))
        {
            return null;
        }

        if (plan.PathOf(control, properties.Parameter) is { } path)
        {
            return new SlotSpec("command", command, path);
        }

        return global::Aioros.Runtime.Slots.ConstantParameters.Describe(parameter) switch
        {
            null => null,
            _ when parameter is null => new SlotSpec("command", command),
            ({ } text, null) => new SlotSpec("command", command) { Values = [text] },
            ({ } text, { } kind) => new SlotSpec("command", command) { Values = [text, kind] },
        };
    }

    /// <summary>
    /// A check box menu item with no command and its checked state bound to write back: its press flips that value, as
    /// the item's click flips it (NAVIGATION-108); nothing for any other menu item (one with a command is described as a button's, ENGINE-486).
    /// </summary>
    public static SlotSpec? Flip(PlanRecorder plan, Control control) =>
        control is MenuItem { ToggleType: MenuItemToggleType.CheckBox, Command: null } item && !LocalBindings.HasBinding(item, MenuItem.CommandProperty)
        && FieldSpecs.WrittenFlag(plan, item, MenuItem.IsCheckedProperty) is { } flipped
            ? new SlotSpec("flip", flipped)
            : null;

    /// <summary>
    /// A drop target: its command's path and its key's (or the key itself), with the paths of its items and of their keys,
    /// so a move posted as a step finds the item's place.
    /// </summary>
    public static SlotSpec? Drop(PlanRecorder plan, Control target)
    {
        if (plan.PathOf(target, Drag.CommandProperty) is not { } command)
        {
            return null;
        }

        var key = plan.PathOf(target, Drag.TargetProperty);
        var items = target is ItemsControl list ? plan.PathOf(list, ItemsControl.ItemsSourceProperty) : null;
        var itemKey = ItemKey(Drag.Items(target)) ?? (target is ItemsControl templated ? ItemKey(TypedItems.Templates(templated).Select(template => template.Build(null)).OfType<Control>().SelectMany(root => root.GetSelfAndLogicalDescendants().OfType<Control>())) : null);
        return new SlotSpec("drop", command, key) { Values = [items ?? string.Empty, items is null ? string.Empty : itemKey ?? string.Empty, key is null ? Drag.Key(Drag.GetTarget(target)) : string.Empty] };
    }

    /// <summary>The path of the first item key binding among the items, realized or built from the list's templates.</summary>
    private static string? ItemKey(IEnumerable<Control> controls) =>
        controls.Select(item => LocalBindings.Of(item, Drag.ItemProperty) is IDescription { Description: { } path } && ElementBindings.IsSimplePath(path) ? path : null).FirstOrDefault(path => path is not null);
}

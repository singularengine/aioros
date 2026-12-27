using Aioros.Markup;
using System.Globalization;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Html.Variants;
using Aioros.Avalonia.Html.Writers;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Aioros.Runtime.Slots;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;

namespace Aioros.Avalonia.Forms;

internal static class FieldSpecs
{
    public static SlotSpec? Of(PlanRecorder plan, Control control) => plan.Planning ? Pressable(control, Lockable(plan, control, Describe(plan, control))) : null;

    /// <summary>
    /// A choice, range, date, time or color input's field bound to the model: locked when the control is written disabled, so
    /// the plan keeps it whatever a post carries, in the variant written disabled when its enabled state follows the model; left to the engine
    /// when its enabled state follows another input, which only the engine settles as the post leaves it (SSR-497).
    /// </summary>
    private static SlotSpec? Lockable(PlanRecorder plan, Control control, SlotSpec? spec) =>
        spec?.Kind is not ("color" or "slider" or "date" or "date-offset" or "time" or "choice-index" or "choice-item" or "row-item" or "choice-indexes" or "combo" or "page") || !Model(spec) ? spec
        : FollowsInput(plan, control) ? null
        : control.IsEffectivelyEnabled ? spec : new SlotSpec(PlanForms.LockedKind);

    /// <summary>Whether the control's enabled state, its own or an ancestor's, is bound to an input of the page or to something the plan does not follow.</summary>
    private static bool FollowsInput(PlanRecorder plan, Control control) =>
        global::Avalonia.VisualTree.VisualExtensions.GetSelfAndVisualAncestors(control).OfType<Control>().Any(element =>
            LocalBindings.Of(element, global::Avalonia.Input.InputElement.IsEnabledProperty) is not null
            && (plan.FlagPath(element, global::Avalonia.Input.InputElement.IsEnabledProperty) is not { } path || LocalPaths.TryRead(path.TrimStart('!'), out _)));

    /// <summary>A button's, menu item's or drop target's field, under the kind that runs nothing when the control is written disabled (SSR-491).</summary>
    private static SlotSpec? Pressable(Control control, SlotSpec? spec) =>
        spec is { Kind: "command" or "drop" } && DisabledPresses.Refuses(control) ? DisabledButtons.Of(spec) : spec;

    /// <summary>Whether the engine posts the control: a library's command runs inside it, the page's code handles its change or a toggle's click (BUTTONS-337), or the page's code brings an element into view (ENGINE-600).</summary>
    private static bool Engines(Control control) =>
        LibraryCommands.Inside(control) || Html.Writers.ChangedFields.Handled(control) || Clicked(control) || Html.Panels.IntoView.Brings(control);

    private static bool Clicked(Control control) => control is ToggleButton && Events.HandledEvents.Calls(control, Events.HandledEvents.Clicked);

    /// <summary>
    /// The field of a toggle of the page's own state whose change the page's code handles: bound as a switch's field, and
    /// answered by the plan only on a post that leaves it as the visitor left it, the engine running the handler on the others (ENGINE-887).
    /// </summary>
    private static SlotSpec? Handled(PlanRecorder plan, Control control) =>
        control is ToggleButton toggle && !LibraryCommands.Inside(control) && !Clicked(control) && !Html.Panels.IntoView.Brings(control)
        && plan.PathOf(toggle, ToggleButton.IsCheckedProperty) is { } path && LocalPaths.TryRead(path, out _)
            ? new SlotSpec(HandledFields.Kind, path, "on")
            : null;

    private static SlotSpec? Describe(PlanRecorder plan, Control control) => control switch
    {
        _ when Engines(control) => Handled(plan, control),
        _ when Html.Variants.BrowserModals.Property(control) is { } open => WrittenFlag(plan, control, open) is { } path ? new SlotSpec("toggle", path, "on") : null,
        _ when Drag.IsTarget(control) => ActionFieldSpecs.Drop(plan, control),
        FilePicker => null,
        ColorPicker picker => Simple(plan, picker, ColorView.ColorProperty, "color"),
        CheckBox check => Check(plan, check),
        RadioButton { Command: not null } radio => CommandToggle(plan, radio),
        RadioButton radio => Radios(plan, radio),
        CommandBarToggleButton toggle => Toggle(plan, toggle, "on"),
        ToggleButton toggle => Toggle(plan, toggle, Enabled(toggle)),
        ToggleSplitButton toggle => Toggle(plan, toggle, Enabled(toggle)),
        TextBox or AutoCompleteBox or NumericUpDown => TextField(plan, control),
        Slider slider => Slider(plan, slider),
        RangeBase range => Range(plan, range),
        CalendarDatePicker picker => Simple(plan, picker, CalendarDatePicker.SelectedDateProperty, "date"),
        DatePicker picker => Simple(plan, picker, DatePicker.SelectedDateProperty, "date-offset"),
        TimePicker picker => Simple(plan, picker, TimePicker.SelectedTimeProperty, "time"),
        ComboBox combo => Combo(plan, combo) ?? Kept(combo, SelectingItemsControl.SelectedIndexProperty, SelectingItemsControl.SelectedItemProperty, SelectingItemsControl.SelectedValueProperty),
        PipsPager pager => Page(plan, pager),
        Panel panel when Html.Variants.BrowserFlags.Property(panel) is { } flag => WrittenFlag(plan, panel, flag) is { } path ? new SlotSpec("toggle", path, "on") : null,
        Expander expander => WrittenFlag(plan, expander, Expander.IsExpandedProperty) is { } open ? new SlotSpec("toggle", open, "on") : null,
        SplitView split when SplitViewWriters.Posted(split) => WrittenFlag(plan, split, SplitView.IsPaneOpenProperty) is { } open ? new SlotSpec("toggle", open, "on") : null,
        TabbedPage tabbed => Tabs(plan, tabbed),
        SelectingItemsControl list => Choice(plan, list),
        DataGrid grid => Rows(plan, grid),
        CalendarDayButton or CalendarButton or Button { TemplatedParent: CalendarItem } => null,
        Button { TemplatedParent: PipsPager pager } button when PagerWriters.IsStep(button) => Step(plan, pager, button),
        Button button when !PagerWriters.IsStep(button) => ActionFieldSpecs.Command(plan, button),
        _ => null,
    };

    /// <summary>
    /// A radio group's field (<see cref="RadioFields"/>), written once for the group: each radio's checked state bound to
    /// write back, through its converter or not, or not bound at all; nothing when one is bound in a way the plan cannot
    /// write back (a converter it cannot rebuild).
    /// </summary>
    private static SlotSpec? Radios(PlanRecorder plan, RadioButton radio)
    {
        var group = Html.Writers.ToggleWriters.RadioGroup(radio);
        var radios = new List<SlotSpec>();
        foreach (var member in group)
        {
            if (Radio(plan, member) is not { } spec)
            {
                return null;
            }

            radios.Add(spec);
        }

        if (!radios.Exists(Model))
        {
            return RadioFields.Spec(radios);
        }

        return group.Exists(member => FollowsInput(plan, member))
            ? null
            : RadioFields.Spec([.. radios.Select((spec, index) => group[index].IsEffectivelyEnabled ? spec : new SlotSpec(PlanForms.LockedKind))]);
    }

    /// <summary>Whether a field writes into the model, not into the page's own state (<see cref="LocalPaths"/>).</summary>
    private static bool Model(SlotSpec spec) => spec.Path is { } path && !LocalPaths.TryRead(NegatedFlags.Source(path), out _);

    private static SlotSpec? Radio(PlanRecorder plan, RadioButton radio)
    {
        if (LocalBindings.Of(radio, ToggleButton.IsCheckedProperty) is not { } binding || !BindingModes.WritesToSource(binding))
        {
            return new SlotSpec("none");
        }

        return BoundConverters.Of(plan, radio, ToggleButton.IsCheckedProperty) is { } converted
            ? converted.Spec
            : WrittenFlag(plan, radio, ToggleButton.IsCheckedProperty) is { } path ? new SlotSpec("check", path) : null;
    }

    private static SlotSpec? Check(PlanRecorder plan, CheckBox check) =>
        check.Command is null && WrittenFlag(plan, check, ToggleButton.IsCheckedProperty) is { } path
            ? new SlotSpec("check", path, Enabled(check)) { Values = [check.IsThreeState ? "three" : "two"] }
            : null;

    private static SlotSpec? Number(PlanRecorder plan, NumericUpDown number) =>
        !Html.Writers.NumberTexts.Typed(number) && Written(plan, number, NumericUpDown.ValueProperty) is { } path
            ? new SlotSpec("number", path) { Values = [Invariant(number.Minimum), Invariant(number.Maximum), number.ClipValueToMinMax ? "clip" : "keep"] }
            : null;

    private static SlotSpec? Slider(PlanRecorder plan, Slider slider) => Range(plan, slider);

    /// <summary>A slider's value, or an app's own range control's (RANGES-65), as the plan binds a range input's post.</summary>
    private static SlotSpec? Range(PlanRecorder plan, RangeBase range) =>
        (range is Slider || RangeWriters.Drawn(range)) && Written(plan, range, RangeBase.ValueProperty) is { } path
            ? new SlotSpec("slider", path) { Values = [Invariant(range.Minimum), Invariant(range.Maximum)] }
            : null;

    private static SlotSpec? Page(PlanRecorder plan, PipsPager pager) =>
        Written(plan, pager, PipsPager.SelectedPageIndexProperty) is { } path
            ? new SlotSpec("page", path, Slots.Operand(plan.PathOf(pager, PipsPager.NumberOfPagesProperty), pager.NumberOfPages))
            : null;

    private static SlotSpec? Step(PlanRecorder plan, PipsPager pager, Button button) =>
        Written(plan, pager, PipsPager.SelectedPageIndexProperty) is { } path
            ? new SlotSpec("page-step", path, Slots.Operand(plan.PathOf(pager, PipsPager.NumberOfPagesProperty), pager.NumberOfPages)) { Values = [PagerWriters.StepOf(button).ToString(CultureInfo.InvariantCulture)] }
            : null;

    private static SlotSpec? Tabs(PlanRecorder plan, TabbedPage tabbed) =>
        Written(plan, tabbed, TabbedPage.SelectedIndexProperty) is { } path
            ? new SlotSpec("choice-index", path) { Values = [(tabbed.Pages?.Cast<object>().Count() ?? 0).ToString(CultureInfo.InvariantCulture)] }
            : null;

    /// <summary>
    /// A radio button with a command, written as a button that posts its press (BUTTONS-332): its command, which the plan
    /// runs when its checked state follows the model one way, so the model the command changes checks it as the engine's
    /// click does (BUTTONS-334); nothing otherwise, so the engine presses it.
    /// </summary>
    private static SlotSpec? CommandToggle(PlanRecorder plan, ToggleButton toggle) =>
        plan.PathOf(toggle, ToggleButton.IsCheckedProperty) is { } path && !LocalPaths.TryRead(NegatedFlags.Source(path), out _)
        && LocalBindings.Of(toggle, ToggleButton.IsCheckedProperty) is { } binding && !BindingModes.WritesToSource(binding)
            ? ActionFieldSpecs.Command(plan, toggle)
            : null;

    private static SlotSpec? Toggle(PlanRecorder plan, ToggleButton toggle, string enabled) =>
        toggle.Command is null && WrittenFlag(plan, toggle, ToggleButton.IsCheckedProperty) is { } path ? new SlotSpec("toggle", path, enabled) : null;

    private static SlotSpec? Toggle(PlanRecorder plan, ToggleSplitButton toggle, string enabled) =>
        toggle.Command is null && WrittenFlag(plan, toggle, ToggleSplitButton.IsCheckedProperty) is { } path ? new SlotSpec("toggle", path, enabled) : null;

    /// <summary>
    /// A text, masked, auto-complete or number box's field. A disabled box, or one written read-only, is locked: the plan
    /// keeps it whatever a post carries; a box whose read-only flag is bound to the model names the flag's path, which
    /// locks it while it holds. A box the post writes back whose enabled or read-only state follows another input is left
    /// to the engine, which locks it as the post leaves it (SSR-473).
    /// </summary>
    private static SlotSpec? TextField(PlanRecorder plan, Control control)
    {
        var readOnly = control is NumericUpDown ? NumericUpDown.IsReadOnlyProperty : control is TextBox ? TextBox.IsReadOnlyProperty : null;
        var flag = readOnly is null ? null : plan.FlagPath(control, readOnly);
        var value = TextValue(plan, control);
        if (value is { Path: not null } && (Follows(control) || (readOnly is not null && flag is null && LocalBindings.Of(control, readOnly) is not null)))
        {
            return null;
        }

        if (!control.IsEffectivelyEnabled || (readOnly is not null && flag is null && control.GetValue(readOnly)))
        {
            return new SlotSpec(PlanForms.LockedKind);
        }

        return flag is not null && value is { Path: not null } ? value with { Argument = flag } : value;
    }

    private static bool Follows(Control control) =>
        global::Avalonia.VisualTree.VisualExtensions.GetSelfAndVisualAncestors(control).Any(static element => LocalBindings.Of(element, global::Avalonia.Input.InputElement.IsEnabledProperty) is not null);

    private static SlotSpec? TextValue(PlanRecorder plan, Control control) => control switch
    {
        MaskedTextBox masked => Masked(plan, masked),
        TextBox box => Text(plan, box, TextBox.TextProperty) ?? Kept(box, TextBox.TextProperty),
        AutoCompleteBox box => Text(plan, box, AutoCompleteBox.TextProperty) ?? Kept(box, AutoCompleteBox.TextProperty),
        NumericUpDown number => Number(plan, number) ?? Kept(number, NumericUpDown.ValueProperty),
        _ => null,
    };

    private static SlotSpec? Text(PlanRecorder plan, Control box, AvaloniaProperty property) => Simple(plan, box, property, "text");

    /// <summary>A masked text box's field: its mask and the options its <see cref="System.ComponentModel.MaskedTextProvider"/> is built with, for the plan to format a posted value as the box coerces its text (TEXT-60).</summary>
    private static SlotSpec? Masked(PlanRecorder plan, MaskedTextBox box)
    {
        if (box.PasswordChar != default || box.Mask is not { Length: > 0 } mask)
        {
            return null;
        }

        return Written(plan, box, TextBox.TextProperty) is { } path
            ? new SlotSpec("masked", path) { Values = [mask, box.PromptChar.ToString(), Flag(box.AsciiOnly), Flag(box.ResetOnSpace), Flag(box.ResetOnPrompt), (box.Culture ?? CultureInfo.CurrentCulture).Name] }
            : Kept(box, TextBox.TextProperty);
    }

    private static string Flag(bool value) => value ? "1" : "0";

    private static SlotSpec? Simple(PlanRecorder plan, Control control, AvaloniaProperty property, string kind) =>
        Written(plan, control, property) is { } path ? new SlotSpec(kind, path) : null;

    private static SlotSpec? Combo(PlanRecorder plan, ComboBox combo)
    {
        if (Written(plan, combo, SelectingItemsControl.SelectedIndexProperty) is { } index)
        {
            return new SlotSpec("choice-index", index, plan.PathOf(combo, ItemsControl.ItemsSourceProperty)) { Values = [combo.ItemCount.ToString(CultureInfo.InvariantCulture)] };
        }

        if (plan.PathOf(combo, SelectingItemsControl.SelectedIndexProperty) is not null || Written(plan, combo, SelectingItemsControl.SelectedItemProperty) is not { } path)
        {
            return null;
        }

        if (plan.PathOf(combo, ItemsControl.ItemsSourceProperty) is { } items)
        {
            return new SlotSpec("combo", path, items);
        }

        if (combo.Items.All(item => item is string))
        {
            return new SlotSpec("combo", path) { Values = [.. combo.Items.Cast<string>()] };
        }

        return combo.ItemsSource is { } list && BoundConverters.StaticMember(list, combo.Items.Select(item => item?.GetType()).OfType<Type>().Distinct()) is { } member
            ? new SlotSpec("combo", path, member)
            : null;
    }

    private static SlotSpec? Choice(PlanRecorder plan, SelectingItemsControl list)
    {
        if (list is MenuItem menuItem)
        {
            return ActionFieldSpecs.Flip(plan, menuItem) ?? ActionFieldSpecs.Command(plan, menuItem);
        }

        if (list is ListBox box && box.SelectionMode.HasFlag(SelectionMode.Multiple))
        {
            return plan.PathOf(box, ListBox.SelectedItemsProperty) is { } chosen && LocalPaths.TryRead(chosen, out _)
                ? new SlotSpec("choice-indexes", chosen) { Values = [box.ItemCount.ToString(CultureInfo.InvariantCulture)] }
                : null;
        }

        var items = plan.PathOf(list, ItemsControl.ItemsSourceProperty);
        if (Written(plan, list, SelectingItemsControl.SelectedIndexProperty) is { } index)
        {
            return new SlotSpec("choice-index", index, items) { Values = [list.ItemCount.ToString(CultureInfo.InvariantCulture)] };
        }

        if (items is not null && Written(plan, list, SelectingItemsControl.SelectedValueProperty) is { } value && Html.Writers.ItemParts.ValueMember(list) is { } member)
        {
            return new SlotSpec("choice-value", value, items) { Values = [member] };
        }

        return items is not null && Written(plan, list, SelectingItemsControl.SelectedItemProperty) is { } item ? new SlotSpec("choice-item", item, items) : null;
    }

    /// <summary>A data grid's selected row, posted as its index in the grid's view, written back to its bound index or item as the engine's binder selects it.</summary>
    private static SlotSpec? Rows(PlanRecorder plan, DataGrid grid)
    {
        var items = plan.PathOf(grid, DataGrid.ItemsSourceProperty);
        if (Written(plan, grid, DataGrid.SelectedIndexProperty) is { } index)
        {
            return new SlotSpec("choice-index", index, items);
        }

        return items is not null && Written(plan, grid, DataGrid.SelectedItemProperty) is { } item ? new SlotSpec("row-item", item, items) : null;
    }

    /// <summary>
    /// A kept field: a value input none of whose value properties is bound to write back, so a post
    /// without it changes nothing on the engine either (<see cref="PlanForms.KeptKind"/>); a check box is never one, since
    /// its absence from a post unchecks it.
    /// </summary>
    private static SlotSpec? Kept(Control control, params AvaloniaProperty[] properties) =>
        properties.All(property => LocalBindings.Of(control, property) is not { } binding || !BindingModes.WritesToSource(binding))
            ? new SlotSpec(PlanForms.KeptKind)
            : null;

    /// <summary>
    /// Whether a post may leave a control's field out with the control kept as it is, which its binder does with a missing
    /// value: a spinner's submit buttons (posted only when pressed), a file input (only with a file chosen), a color input
    /// (only while enabled) (SSR-472).
    /// </summary>
    public static bool Optional(Control control) => control is ButtonSpinner or FilePicker or ColorPicker;

    /// <summary>
    /// Whether a value input's value goes nowhere (SSR-292): no name another control may read it by, and none of its value
    /// properties bound to write back, as a showcase's controls are; the browser then does not count its edits as the
    /// visitor's unsaved changes or keep them as drafts.
    /// </summary>
    public static bool IsLocal(Control control) => string.IsNullOrEmpty(control.Name) && control switch
    {
        ToggleButton toggle => !Html.Writers.ToggleWriters.Presses(toggle) && Unwritten(toggle, ToggleButton.IsCheckedProperty),
        TextBox box => Unwritten(box, TextBox.TextProperty),
        AutoCompleteBox box => Unwritten(box, AutoCompleteBox.TextProperty, AutoCompleteBox.SelectedItemProperty),
        NumericUpDown number => Unwritten(number, NumericUpDown.ValueProperty),
        Slider slider => Unwritten(slider, RangeBase.ValueProperty),
        ComboBox combo => Unwritten(combo, SelectingItemsControl.SelectedIndexProperty, SelectingItemsControl.SelectedItemProperty, SelectingItemsControl.SelectedValueProperty),
        CalendarDatePicker picker => Unwritten(picker, CalendarDatePicker.SelectedDateProperty),
        DatePicker picker => Unwritten(picker, DatePicker.SelectedDateProperty),
        TimePicker picker => Unwritten(picker, TimePicker.SelectedTimeProperty),
        ColorPicker picker => Unwritten(picker, ColorView.ColorProperty),
        _ => false,
    };

    /// <summary>
    /// Whether a post into a value input reaches the model: one of its value properties is bound to write back, or the input
    /// is of a kind whose value the framework does not know, so a disabled one is kept as it is (ENGINE-518).
    /// </summary>
    public static bool WritesBack(Control control) => control switch
    {
        ToggleButton toggle => !Unwritten(toggle, ToggleButton.IsCheckedProperty),
        Slider slider => !Unwritten(slider, RangeBase.ValueProperty),
        CalendarDatePicker picker => !Unwritten(picker, CalendarDatePicker.SelectedDateProperty),
        DatePicker picker => !Unwritten(picker, DatePicker.SelectedDateProperty),
        TimePicker picker => !Unwritten(picker, TimePicker.SelectedTimeProperty),
        ColorPicker picker => !Unwritten(picker, ColorView.ColorProperty),
        ListBox list => !Unwritten(list, SelectingItemsControl.SelectedIndexProperty, SelectingItemsControl.SelectedItemProperty, SelectingItemsControl.SelectedValueProperty, ListBox.SelectedItemsProperty),
        SelectingItemsControl list => !Unwritten(list, SelectingItemsControl.SelectedIndexProperty, SelectingItemsControl.SelectedItemProperty, SelectingItemsControl.SelectedValueProperty),
        _ => true,
    };

    private static bool Unwritten(Control control, params AvaloniaProperty[] properties) =>
        properties.All(property => LocalBindings.Of(control, property) is not { } binding || !BindingModes.WritesToSource(binding));

    internal static string? Written(PlanRecorder plan, AvaloniaObject control, AvaloniaProperty property) =>
        plan.PathOf(control, property) is { } path && (LocalPaths.TryRead(path, out _) || (LocalBindings.Of(control, property) is { } binding && BindingModes.WritesToSource(binding))) ? path : null;

    /// <summary>
    /// The path a two-way <c>bool</c> state writes back: a negated binding's written with its negations (<c>!Path</c>,
    /// <c>!!Path</c>), which a post writes as Avalonia's logical not does (ENGINE-548), or nothing when it does not write
    /// back; otherwise the bound path (<see cref="Written"/>).
    /// </summary>
    internal static string? WrittenFlag(PlanRecorder plan, AvaloniaObject control, AvaloniaProperty property) =>
        plan.Negations(control, property) is { } negated
            ? LocalBindings.Of(control, property) is { } binding && BindingModes.WritesToSource(binding) ? negated : null
            : Written(plan, control, property);

    private static string Enabled(Control control) => control.IsEffectivelyEnabled ? "on" : "off";

    private static string Invariant(IFormattable number) => number.ToString(null, CultureInfo.InvariantCulture);
}

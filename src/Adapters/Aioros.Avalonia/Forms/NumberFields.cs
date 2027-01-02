using System.Globalization;
using Aioros.Avalonia.Html.Writers;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Aioros.Runtime.Slots;
using Avalonia.Controls;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// A number box's field and its spinner's: a box the number input shows is a <c>number</c> field, one whose format it
/// cannot show is a text input the plan binds as Avalonia parses typed text (TEXT-250), and that box's spinner spins it as
/// Avalonia does (TEXT-251); nothing when the plan cannot follow the box (<see cref="NumberTexts.Plannable"/>).
/// </summary>
internal static class NumberFields
{
    public static SlotSpec? Number(PlanRecorder plan, NumericUpDown number) =>
        FieldSpecs.Written(plan, number, NumericUpDown.ValueProperty) is not { } path ? null
        : !NumberTexts.Typed(number) ? new SlotSpec("number", path) { Values = [Invariant(number.Minimum), Invariant(number.Maximum), Clip(number)] }
        : NumberTexts.Plannable(number) ? new SlotSpec(TypedNumbers.TextKind, path)
        {
            Values = [Invariant(number.Minimum), Invariant(number.Maximum), Clip(number), number.FormatString, ((int)number.ParsingNumberStyle).ToString(CultureInfo.InvariantCulture)],
        }
        : null;

    /// <summary>The field of a typed number box's spinner, locked when the box may not spin, as no direction is then valid; nothing for any other control.</summary>
    public static SlotSpec? Spinner(PlanRecorder plan, Control control) =>
        control is not ButtonSpinner { TemplatedParent: NumericUpDown number } || !NumberTexts.Typed(number) || !NumberTexts.Plannable(number)
        || FieldSpecs.Written(plan, number, NumericUpDown.ValueProperty) is not { } path ? null
        : !number.AllowSpin || number.IsReadOnly || number.Increment == 0 ? new SlotSpec(PlanForms.LockedKind)
        : new SlotSpec(TypedNumbers.SpinKind, path)
        {
            Values = [Invariant(number.Minimum), Invariant(number.Maximum), Invariant(number.Increment), Set(number, NumericUpDown.MinimumProperty), Set(number, NumericUpDown.MaximumProperty)],
        };

    private static string Clip(NumericUpDown number) => number.ClipValueToMinMax ? "clip" : "keep";

    private static string Set(NumericUpDown number, global::Avalonia.AvaloniaProperty property) => number.IsSet(property) ? "1" : "0";

    private static string Invariant(decimal number) => number.ToString(null, CultureInfo.InvariantCulture);
}

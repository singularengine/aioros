using System.Globalization;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A number box whose format the number input cannot show (TEXT-235): its text input as a WAI-ARIA spin button framed with
/// its template's spinner, whose increase and decrease buttons post its <c>ButtonSpinner</c>'s field and spin it as
/// Avalonia's buttons do, disabled past a limit (<c>SetValidSpinDirection</c>), and whose Up and Down keys click them
/// through the keyboard module (TEXT-236).
/// </summary>
internal static class SpinningNumbers
{
    private const string SpinKey = "number-spinner";

    public static void Write(HtmlContext context, NumericUpDown number, ParentKind parent, TextBox field, Frame frame, string? sized)
    {
        RequireLiteral(context, number, NumericUpDown.AllowSpinProperty, NumericUpDown.ShowButtonSpinnerProperty, NumericUpDown.ButtonSpinnerLocationProperty, NumericUpDown.IsReadOnlyProperty);
        var spinner = number.GetVisualDescendants().OfType<ButtonSpinner>().FirstOrDefault(static each => each.Name == "PART_Spinner");
        var look = FieldLooks.Classes(context, number, parent, field, frame with { Padding = default }, null, framed: true);
        context.Sheet.AddRule("nus", ":where(.nus){display:flex;flex-direction:row;align-items:stretch;overflow:hidden;cursor:text}:where(.nus)>input{flex:1 1 auto;min-width:0;margin:0;border:0;border-radius:0;background:transparent;color:inherit;font:inherit;text-align:inherit}\n");
        var left = number.ButtonSpinnerLocation == Location.Left;
        context.Plan.Literal("<label");
        context.Root(number, CssValues.Join("nus", look.Classes), look.Style, attributes: false);
        context.Plan.Literal(">");
        if (left && spinner is not null)
        {
            WriteSteps(context, number, spinner, left);
        }

        context.Plan.Literal("<input type=\"text\" inputmode=\"decimal\" role=\"spinbutton\"");
        context.Attributes(number);
        context.Plan.Literal(" name=\"f");
        context.Field(number);
        context.Plan.Literal("\"");
        context.Invalid(number);
        var padding = number.Padding == default ? null : context.Sheet.Class(null, new(CssValues.Padding(number.Padding)));
        var text = CssValues.Join(CssValues.Join(sized, FieldLooks.Text(context, field)), padding);
        context.Plan.Literal(string.IsNullOrEmpty(text) ? string.Empty : $" class=\"{text}\"");
        context.Plan.Literal(number.AllowSpin && spinner is not null ? " data-aioros-spin" : string.Empty);
        context.Plan.Literal(" aria-valuenow=\"");
        TextWriters.WriteValue(context, number, NumericUpDown.ValueProperty, Slots.FormatOf("invariant", null));
        context.Plan.Literal("\"");
        Limit(context, number, "aria-valuemin", NumericUpDown.MinimumProperty, decimal.MinValue);
        Limit(context, number, "aria-valuemax", NumericUpDown.MaximumProperty, decimal.MaxValue);
        TextInputWriters.WriteFlags(context, number);
        context.Plan.Literal(ChangedFields.Checked(number, NumericUpDown.ValueProperty));
        context.Plan.Literal(" value=\"");
        TextWriters.WriteValue(context, number, NumericUpDown.ValueProperty, NumberTexts.Format(number));
        context.Plan.Literal("\">");
        if (!left && spinner is not null)
        {
            WriteSteps(context, number, spinner, left);
        }

        context.Plan.Literal("</label>");
    }

    private static void WriteSteps(HtmlContext context, NumericUpDown number, ButtonSpinner spinner, bool left)
    {
        var name = SplitWriters.SpinClass(context, spinner, left);
        foreach (var (value, label, top) in new[] { ("increase", "Increase", true), ("decrease", "Decrease", false) })
        {
            context.Plan.Literal("<button type=\"submit\" name=\"f");
            if (top)
            {
                context.Field(spinner, SpinKey);
            }
            else
            {
                context.Plan.Add(new SameIdNode(SpinKey));
            }

            context.Plan.Literal($"\" value=\"{value}\" tabindex=\"-1\" aria-label=\"{label}\" class=\"{name}\"");
            context.Plan.Literal(number.ShowButtonSpinner ? string.Empty : " hidden");
            Disabled(context, number, top);
            context.Plan.Literal($">{(top ? SplitWriters.IncreaseGlyph : SplitWriters.DecreaseGlyph)}</button>");
        }
    }

    /// <summary>
    /// Whether a step button is disabled as Avalonia's <c>SetValidSpinDirection</c> leaves it: always for a read-only box,
    /// one with no increment or a disabled one, and at its limit for a value that reached it; the plan compares the
    /// model's value with the limit at each render.
    /// </summary>
    private static void Disabled(HtmlContext context, NumericUpDown number, bool top)
    {
        if (number.IsReadOnly || number.Increment == 0 || !number.IsEffectivelyEnabled)
        {
            context.Plan.Literal(" disabled");
            return;
        }

        var limit = top ? NumericUpDown.MaximumProperty : NumericUpDown.MinimumProperty;
        if (!context.Plan.Planning)
        {
            context.Plan.Literal(AtEnd(number, top) ? " disabled" : string.Empty);
            return;
        }

        if (context.Plan.BoundPath(number, NumericUpDown.ValueProperty) is not { } path || (context.Plan.BoundPath(number, limit) is null && context.Plan.ReadsModel(number, limit)))
        {
            Literal(context, number, top, limit);
            return;
        }

        var operand = context.Plan.BoundPath(number, limit) ?? "#" + number.GetValue(limit).ToString(CultureInfo.InvariantCulture);
        var end = Slots.Of(new SlotSpec(top ? "spin-top" : "spin-bottom", path, operand));
        context.Plan.Add(new ConditionNode(end.Getter, [new LiteralNode(" disabled")]) { Source = end.Spec });
    }

    private static void Literal(HtmlContext context, NumericUpDown number, bool top, AvaloniaProperty limit)
    {
        if (context.Plan.ReadsModel(number, NumericUpDown.ValueProperty) || context.Plan.ReadsModel(number, limit))
        {
            context.Plan.Fail($"NumericUpDown.Value or {limit.Name} is bound through more than a path");
            return;
        }

        context.Plan.Literal(AtEnd(number, top) ? " disabled" : string.Empty);
    }

    private static bool AtEnd(NumericUpDown number, bool top) => number.Value is { } value && (top ? value >= number.Maximum : value <= number.Minimum);

    private static void Limit(HtmlContext context, NumericUpDown number, string name, StyledProperty<decimal> property, decimal none)
    {
        if (LocalBindings.IsBound(number, property))
        {
            context.Plan.Literal($" {name}=\"");
            TextWriters.WriteValue(context, number, property, Slots.FormatOf("invariant", null));
            context.Plan.Literal("\"");
            return;
        }

        var value = number.GetValue(property);
        context.Plan.Literal(value != none ? $" {name}=\"{value.ToString("0.############################", CultureInfo.InvariantCulture)}\"" : string.Empty);
    }

    private static void RequireLiteral(HtmlContext context, Control control, params AvaloniaProperty[] properties)
    {
        if (context.Plan.Planning && properties.FirstOrDefault(property => context.Plan.ReadsModel(control, property)) is { } bound)
        {
            context.Plan.Fail($"{control.GetType().Name}.{bound.Name} is bound");
        }
    }
}

using System.Text;
using Aioros.Avalonia.Forms;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Calendar = Avalonia.Controls.Calendar;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A button whose content holds interactive controls of its own (a card with steppers): HTML allows no interactive content
/// inside a <c>&lt;button&gt;</c>, so it is a <c>&lt;div&gt;</c> in the button's box and look, its press a posting button
/// stretched under its content and named by it, and the content's own controls above it, as a card whose whole surface is
/// one link under the controls it holds (Inclusive Components' "Cards", Bootstrap's <c>stretched-link</c>), which takes its place in the tab order (FOCUS-56); Avalonia's inner
/// buttons handle their own presses, so the outer one never sees them (BUTTONS-333).
/// </summary>
internal static class HoldingButtons
{
    private const string Key = "holding";

    private const string Rules =
        ":where(.bo){position:relative;display:inline-grid;align-items:center;justify-items:center;border-style:solid;text-align:center;cursor:pointer}.bo{isolation:isolate}"
        + ".bo>.bp{position:absolute;inset:0;z-index:-1;margin:0;padding:0;border:0;background:none;border-radius:inherit;font:inherit;color:inherit}"
        + ".bo>.bc,.bo>.bc *{pointer-events:none}.bo>.bc :is(button,a,input,select,textarea,label,summary,[tabindex]),.bo>.bc :is(button,a,input,select,textarea,label,summary,[tabindex]) *{pointer-events:auto}\n";

    /// <summary>A button's states, its pressed and focused ones read from the press stretched under its content, so a press of a control it holds does not press it.</summary>
    public static readonly (string Pseudo, string Selector)[] States = [(":pointerover", "hover"), (":pressed", "has(>.bp:active)"), (":focus-visible", "has(>.bp:focus-visible)")];

    /// <summary>Whether a posting button's own content holds a control the web writes as interactive content.</summary>
    public static bool Holds(Button button) =>
        button.GetLogicalDescendants().OfType<Control>().Any(static control => control is Button or TextBox or AutoCompleteBox or NumericUpDown or SelectingItemsControl
            or Slider or ScrollBar or DatePicker or TimePicker or CalendarDatePicker or Calendar or ColorPicker or ButtonSpinner);

    public static void Write(HtmlContext context, Button button, Look look, StringBuilder style, Control? parts, bool option)
    {
        context.Sheet.AddRule("bo", Rules);
        context.Plan.Literal("<div");
        context.Untabbed = button;
        context.Root(button, CssValues.Join("bo", context.Sheet.States(look)), style);
        context.Untabbed = null;
        context.Plan.Literal("><button type=\"submit\" name=\"_btn\" class=\"bp\" value=\"");
        context.Button(button, Key);
        context.Plan.Literal("|");
        context.Plan.Value(button, Button.CommandParameterProperty, ValueFormat.Parameter);
        context.Plan.Literal("\"" + HotKeys.Attributes(button) + ButtonWriters.Repeats(button) + (button.IsDefault ? " data-aioros-default" : string.Empty));
        ButtonWriters.Unfocusable(context, button);
        TabOrder.Write(context.Plan, button);
        context.Plan.Literal(" aria-labelledby=\"bc");
        context.Plan.Add(new SameIdNode(Key));
        context.Plan.Literal(button.IsEffectivelyEnabled ? "\"></button>" : "\" disabled></button>");
        context.Plan.Literal("<span class=\"bc\" style=\"display:contents\" id=\"bc");
        context.Plan.Add(new SameIdNode(Key));
        context.Plan.Literal("\">");
        ButtonWriters.WriteInside(context, button, parts, option);
        context.Plan.Literal("</span></div>");
    }
}

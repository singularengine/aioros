using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using System.Globalization;
using System.Text;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace Aioros.Avalonia.Html.Writers;

internal static class DateWriters
{
    private static readonly (string Pseudo, string Selector)[] PickerStates = [(":pointerover", "hover"), (":focus-within", "focus")];

    public static void WriteCalendarDatePicker(HtmlContext context, CalendarDatePicker picker, ParentKind parent)
    {
        if (ThemedDatePickerWriters.Writes(picker))
        {
            ThemedDatePickerWriters.Write(context, picker, parent);
            return;
        }

        var look = ThemeLooks.Of(picker, "Background", PickerStates);
        var end = CalendarGlyphs.End(picker);
        look = look with { Css = look.Css + Inset(picker, end) };
        var input = new Input(picker, parent, look, TextHeight(context, picker), "date", NaturalWidth(picker) - picker.Padding.Left - picker.Padding.Right - picker.BorderThickness.Left - picker.BorderThickness.Right - (LocalBindings.IsBound(picker, TemplatedControl.PaddingProperty) ? 0 : end)) { Glyph = end > 0 };
        WriteInput(context, input, CalendarDatePicker.SelectedDateProperty, Slots.FormatOf("date"), string.Empty, () =>
        {
            Limit(context, picker, "min", CalendarDatePicker.DisplayDateStartProperty);
            Limit(context, picker, "max", CalendarDatePicker.DisplayDateEndProperty);
        });
    }

    /// <summary>
    /// The height Fluent's template gives a calendar date picker: its text box's minimum height, or its field's where
    /// validation messages wrap it, with the border the text box takes as its margin (<c>Margin="{TemplateBinding BorderThickness}"</c>).
    /// </summary>
    private static double TextHeight(HtmlContext context, CalendarDatePicker picker)
    {
        ThemeLooks.ExpandTemplates(picker);
        var text = context.Wrapped.Contains(picker) ? context.MinHeight(picker) : RangeParts.Part<TextBox>(picker, "PART_TextBox")?.MinHeight ?? 0;
        return text + picker.BorderThickness.Top + picker.BorderThickness.Bottom;
    }

    /// <summary>
    /// The padding of a calendar date picker's input: the picker's own, which Fluent's template gives its text box
    /// (<c>Padding="{TemplateBinding Padding}"</c> on <c>PART_TextBox</c>), so its text starts past it; a bound one is the
    /// box's inline slot; past its end, the room of the calendar glyph's button (<see cref="CalendarGlyphs"/>).
    /// </summary>
    private static string Inset(CalendarDatePicker picker, double end) =>
        LocalBindings.IsBound(picker, TemplatedControl.PaddingProperty)
            ? string.Empty
            : CssValues.Padding(picker.Padding) + $"padding-inline-end:{CssValues.Px(picker.Padding.Right + end)};";

    private static string Limit(string name, DateTime? date) => date is null ? string.Empty : $" {name}=\"{Date(date)}\"";

    /// <summary>A picker's limit as its attribute: a slot of the model's date when it is bound (empty, which sets no limit, for none), the date otherwise.</summary>
    private static void Limit(HtmlContext context, CalendarDatePicker picker, string name, StyledProperty<DateTime?> property)
    {
        if (!LocalBindings.IsBound(picker, property))
        {
            context.Plan.Literal(Limit(name, picker.GetValue(property)));
            return;
        }

        context.Plan.Literal($" {name}=\"");
        RangeParts.Slot(context, picker, property, Slots.FormatOf("date"));
        context.Plan.Literal("\"");
    }

    public static void WriteDatePicker(HtmlContext context, DatePicker picker, ParentKind parent)
    {
        var range = string.Create(CultureInfo.InvariantCulture, $" min=\"{picker.MinYear.Year:D4}-01-01\" max=\"{picker.MaxYear.Year:D4}-12-31\"");
        WriteInput(context, new Input(picker, parent, FlyoutLook(picker), FlyoutHeight(picker), "date"), DatePicker.SelectedDateProperty, Slots.FormatOf("date"), range);
    }

    /// <summary>
    /// A time picker as a time input, which the browser draws on its own locale's clock, stepped by the picker's increment;
    /// one on the 24-hour clock (<c>ClockIdentifier="24HourClock"</c>) as a text input that takes only the times its
    /// increments reach, written <c>HH:mm</c> as its flyout shows them, since a time input cannot be given a clock.
    /// </summary>
    public static void WriteTimePicker(HtmlContext context, TimePicker picker, ParentKind parent)
    {
        var seconds = picker.UseSeconds;
        var step = seconds ? picker.SecondIncrement : picker.MinuteIncrement * 60;
        var format = Slots.FormatOf("time", seconds ? "seconds" : "minutes");
        if (picker.ClockIdentifier == "24HourClock")
        {
            var pattern = "([01][0-9]|2[0-3]):" + Steps(picker.MinuteIncrement) + (seconds ? ":" + Steps(picker.SecondIncrement) : string.Empty);
            var placeholder = seconds ? "HH:mm:ss" : "HH:mm";
            WriteInput(context, new Input(picker, parent, FlyoutLook(picker), FlyoutHeight(picker), "text"), TimePicker.SelectedTimeProperty, format, $" inputmode=\"numeric\" pattern=\"{pattern}\" placeholder=\"{placeholder}\" maxlength=\"{placeholder.Length}\"");
            return;
        }

        WriteInput(context, new Input(picker, parent, FlyoutLook(picker), FlyoutHeight(picker), "time"), TimePicker.SelectedTimeProperty, format, string.Create(CultureInfo.InvariantCulture, $" step=\"{step}\""));
    }

    /// <summary>The two-digit minutes or seconds an increment reaches from 0, as a pattern's choice.</summary>
    private static string Steps(int increment) =>
        increment <= 1 ? "[0-5][0-9]" : "(" + string.Join('|', Enumerable.Range(0, (59 / increment) + 1).Select(step => (step * increment).ToString("D2", CultureInfo.InvariantCulture))) + ")";

    public static bool TryDate(string? text, out DateTime? date) => Runtime.Slots.FieldValues.TryDate(text, out date);

    public static bool TryTime(string? text, out TimeSpan? time) => Runtime.Slots.FieldValues.TryTime(text, out time);

    internal static string Date(object? value) => value switch
    {
        DateTime date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTimeOffset date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _ => string.Empty,
    };

    private static void WriteInput(HtmlContext context, Input input, AvaloniaProperty property, Format format, string attributes, Action? bound = null)
    {
        var control = input.Control;
        var style = context.Box(control, input.Parent);
        BoxStyles.Font(style, control.FontSize, control.FontWeight, control.Foreground);
        style.Append(input.Look.Css);
        style.Append(Least(control, input.Height));
        style.Append(double.IsNaN(control.Width) && (control.HorizontalAlignment != HorizontalAlignment.Stretch || input.Parent == ParentKind.Wrap || !double.IsNaN(input.Intrinsic)) ? "width:auto;" : string.Empty);
        style.Append(double.IsNaN(control.Width) && !double.IsNaN(input.Intrinsic) ? IntrinsicWidths.Of(input.Intrinsic) : string.Empty);
        var states = context.Sheet.States(input.Look);
        var glyph = input.Glyph && control is CalendarDatePicker picker ? CalendarGlyphs.Input(context, picker, style) : (Class: string.Empty, Anchor: string.Empty);
        context.Plan.Literal($"<input type=\"{input.Type}\" name=\"f");
        context.Field(control);
        context.Plan.Literal("\" value=\"");
        RangeParts.Slot(context, control, property, format);
        context.Plan.Literal($"\"{attributes}{ChangedFields.Checked(control, property)}");
        bound?.Invoke();
        context.Root(control, CssValues.Join(states, glyph.Class), style, glyph.Anchor.Length > 0 ? $"anchor-name:{glyph.Anchor}" : null);
        context.Plan.Literal($"{RangeParts.Disabled(control)}>");
        if (glyph.Anchor.Length > 0)
        {
            CalendarGlyphs.Write(context, (CalendarDatePicker)control, glyph.Anchor);
        }
    }

    /// <summary>
    /// The least height of a picker's input: the height its template's parts give it, no more than its <c>MaxHeight</c> and
    /// no less than its <c>MinHeight</c>, as <c>Layoutable.MeasureCore</c> clamps a desired height; none where a height of its
    /// own, set or bound, sizes it instead.
    /// </summary>
    private static string Least(Control control, double natural)
    {
        if (!double.IsNaN(control.Height) || LocalBindings.IsBound(control, Layoutable.HeightProperty))
        {
            return string.Empty;
        }

        var held = LocalBindings.IsBound(control, Layoutable.MaxHeightProperty) ? natural : Math.Min(natural, control.MaxHeight);
        return $"min-height:{CssValues.Px(LocalBindings.IsBound(control, Layoutable.MinHeightProperty) ? held : Math.Max(held, control.MinHeight))};";
    }

    private static Look FlyoutLook(TemplatedControl picker)
    {
        if (RangeParts.Part<Button>(picker, "PART_FlyoutButton") is not { } button)
        {
            return Look.None;
        }

        var css = new StringBuilder();
        BoxStyles.Fill(css, button.Background, button.BorderBrush, button.BorderThickness, button.CornerRadius, new Thickness(0, 0, 0, 0));
        css.Append("padding:0 8px;");
        if (!picker.IsEffectivelyEnabled)
        {
            return new Look(css.ToString(), []);
        }

        var classes = (IPseudoClasses)button.Classes;
        classes.Add(":pointerover");
        var hover = $"background:{RangeParts.Color(button.Background)};border-color:{RangeParts.Color(button.BorderBrush)};";
        classes.Remove(":pointerover");
        return new Look(css.ToString(), [new LookState("hover", hover)]);
    }

    /// <summary>The width Avalonia measures a calendar date picker at with unbounded room (less its padding and border, which the input's box adds), where its text is the page's own: a date the model gives would make the page's style follow the model, and a native date input is as wide for every date.</summary>
    private static double NaturalWidth(CalendarDatePicker picker) =>
        LocalBindings.IsBound(picker, CalendarDatePicker.SelectedDateProperty) || LocalBindings.IsBound(picker, CalendarDatePicker.TextProperty)
            ? double.NaN
            : IntrinsicWidths.Unbounded(picker);

    private static double FlyoutHeight(TemplatedControl picker) =>
        Math.Round(picker.FontSize * 1.21) + 11;

    /// <summary>
    /// What an input is written from; <see cref="Intrinsic"/>, the width Avalonia measures the control at with unbounded
    /// room, a calendar date picker's text box and button (Fluent's <c>CalendarDatePicker.xaml</c>), which is the date
    /// input's width where its parent sizes it by its content (<see cref="IntrinsicWidths"/>), NaN to keep the browser's.
    /// </summary>
    private readonly record struct Input(TemplatedControl Control, ParentKind Parent, Look Look, double Height, string Type, double Intrinsic = double.NaN)
    {
        public bool Glyph { get; init; }
    }
}

using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// The calendar glyph Fluent's calendar date picker draws in its drop-down button (<c>FluentCalendarDatePickerButton</c>
/// in Avalonia 12.2.1 <c>src/Avalonia.Themes.Fluent/Controls/CalendarDatePicker.xaml:14-61</c>): a 20 by 24 grid of four
/// rows sized 23, 19, 19 and 19 stars, a bordered header row with a dot at its center, a body bordered on three sides
/// and today's day in it, in the button's column at the end of the picker, past the text box. The date input keeps the
/// browser's picker button, made transparent and laid where the glyph is, so a press on the glyph opens the browser's
/// calendar; the glyph is written right after the input as a box on it (CSS anchor positioning, as adorners are), which
/// lets presses through to the input, and its day is today's at each render. It takes the picker's direction, so a
/// right-to-left picker draws it at its left as Avalonia mirrors the template's grid, and the date's text, which the
/// browser keeps at the input's left, is aligned to its right there, as the text box's left content alignment mirrors.
/// </summary>
internal static class CalendarGlyphs
{
    private const double Width = 20;
    private const double Height = 24;
    private const double Header = Height * 23 / 80;

    /// <summary>The room the glyph's button takes at the end of the picker, its margins included; 0 without one.</summary>
    public static double End(CalendarDatePicker picker) =>
        Button(picker) is { } button ? button.Margin.Left + Side(button) + button.Margin.Right : 0;

    /// <summary>
    /// The class that lays the input's transparent picker button over the glyph, and the anchor the glyph is placed on,
    /// an anchor's mark so each render's input has its own; none where the input is already an anchor.
    /// </summary>
    public static (string Class, string Anchor) Input(HtmlContext context, CalendarDatePicker picker, StringBuilder style)
    {
        if (Button(picker) is not { } button || style.ToString().Contains("anchor-name:", StringComparison.Ordinal))
        {
            return (string.Empty, string.Empty);
        }

        var end = button.Margin.Right - picker.BorderThickness.Right;
        var start = picker.HorizontalContentAlignment == HorizontalAlignment.Left;
        var name = "cdi" + CssValues.Hash(CssValues.Px(end) + "|" + CssValues.Px(Side(button)) + "|" + start);
        var mirrored = start ? $"input.{name}:dir(rtl){{text-align:right}}" : string.Empty;
        context.Sheet.AddRule(name, $":where(input.{name}){{position:relative}}{mirrored}input.{name}::-webkit-calendar-picker-indicator{{position:absolute;top:0;bottom:0;inset-inline-end:{CssValues.Px(end)};margin:auto 0;padding:0;width:{CssValues.Px(Side(button))};height:{CssValues.Px(Height)};opacity:0;cursor:pointer}}\n");
        return (name, "--" + PopoverMarks.Anchor(context.Fields.Count));
    }

    /// <summary>The glyph, written right after the input it lies on.</summary>
    public static void Write(HtmlContext context, CalendarDatePicker picker, string anchor)
    {
        if (Button(picker) is not { } button)
        {
            return;
        }

        var day = button.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault();
        var size = day?.FontSize ?? 12;
        var name = "cdg" + CssValues.Hash(CssValues.Px(button.Margin.Left) + "|" + CssValues.Px(button.Margin.Right) + "|" + CssValues.Px(Side(button)) + "|" + CssValues.Px(size));
        context.Sheet.AddRule(name, Css(name, button, size));
        var color = RangeParts.Color(day?.Foreground ?? button.Foreground);
        context.Plan.Literal($"<span aria-hidden=\"true\"{HtmlContext.Direction(picker)} class=\"{name}\" style=\"position-anchor:{anchor}\"><span style=\"color:{color}\"><i></i><i></i><i></i><b>");
        if (context.Plan.Planning)
        {
            var today = Slots.Of(new SlotSpec("today"));
            context.Plan.Add(new ValueNode(today.Getter) { Source = today.Spec });
        }
        else
        {
            context.Plan.Text(DateTime.Today.Day.ToString(CultureInfo.InvariantCulture));
        }

        context.Plan.Literal("</b></span></span>");
    }

    private static string Css(string name, Button button, double size)
    {
        var header = CssValues.Px(Header);
        var body = CssValues.Px(Header - 1);
        return $".{name}{{position:absolute;top:anchor(top);left:anchor(left);width:anchor-size(width);height:anchor-size(height);display:flex;justify-content:flex-end;align-items:center;pointer-events:none;z-index:1}}"
            + $".{name}>span{{position:relative;flex:none;box-sizing:border-box;width:{CssValues.Px(Side(button))};height:{CssValues.Px(Height)};margin-inline:{CssValues.Px(button.Margin.Left)} {CssValues.Px(button.Margin.Right)}}}"
            + $".{name} i{{position:absolute;box-sizing:border-box;inset-inline:{CssValues.Px((Side(button) - Width) / 2)}}}"
            + $".{name} i:nth-child(1){{top:0;height:{header};border:1px solid currentColor;border-radius:2px 2px 0 0}}"
            + $".{name} i:nth-child(2){{top:{body};bottom:0;border:1px solid currentColor;border-top:0;border-radius:0 0 2px 2px}}"
            + $".{name} i:nth-child(3){{top:{CssValues.Px((Header - 3) / 2)};height:3px;width:3px;inset-inline:auto;left:{CssValues.Px((Side(button) - 3) / 2)};border-radius:50%;background:currentColor}}"
            + $".{name} b{{position:absolute;inset-inline:0;top:{body};bottom:0;display:flex;align-items:center;justify-content:center;font-size:{CssValues.Px(size)};font-weight:400;line-height:normal}}\n";
    }

    private static double Side(Button button) => double.IsNaN(button.Width) ? Width : button.Width;

    private static Button? Button(CalendarDatePicker picker)
    {
        ThemeLooks.ExpandTemplates(picker);
        return RangeParts.Part<Button>(picker, "PART_Button") is { IsVisible: true } button ? button : null;
    }
}

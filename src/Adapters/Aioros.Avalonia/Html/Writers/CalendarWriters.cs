using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Calendar = Avalonia.Controls.Calendar;

namespace Aioros.Avalonia.Html.Writers;

internal static class CalendarWriters
{
    internal const string Up = "<svg viewBox=\"0 0 42 40\" width=\"42\" height=\"40\"><path d=\"M12 24 21 15 30 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.2\"/></svg>";

    internal const string Down = "<svg viewBox=\"0 0 42 40\" width=\"42\" height=\"40\"><path d=\"M12 15 21 24 30 15\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.2\"/></svg>";

    private static readonly (string Pseudo, string Class)[] CellStates = [(":inactive", "o"), (":today", "t"), (":selected", "s"), (":blackout", "b")];

    /// <summary>
    /// Fluent's calendar: its header button, its previous and next buttons and the cells of the view it shows, each a
    /// posting button in Fluent's look, the view it hides written <c>hidden</c> with a bare button per cell, so every mode
    /// numbers its buttons alike in the template's order, and the hidden field naming what it shows (<see cref="Forms.CalendarPosts"/>).
    /// </summary>
    public static void WriteCalendar(HtmlContext context, Calendar calendar, ParentKind parent)
    {
        if (ThemedCalendarWriters.Writes(calendar))
        {
            ThemedCalendarWriters.Write(context, calendar, parent);
            return;
        }

        var month = calendar.DisplayMode == CalendarMode.Month;
        if (calendar.GetVisualDescendants().OfType<CalendarItem>().FirstOrDefault() is not { } item
            || RangeParts.Part<Grid>(item, "PART_MonthView") is not { } days
            || RangeParts.Part<Grid>(item, "PART_YearView") is not { } year)
        {
            return;
        }

        var header = RangeParts.Part<Button>(item, "PART_HeaderButton");
        var style = context.Box(calendar, parent);
        var classes = context.Classes(calendar, CalendarClass(context.Sheet, calendar, item, month, header?.IsEffectivelyEnabled ?? true), style);
        var layer = Layer(context, calendar);
        if (context.Plan.Planning && (LocalBindings.IsBound(calendar, Calendar.SelectedDateProperty) || LocalBindings.IsBound(calendar, Calendar.DisplayDateProperty) || context.Plan.Locals.ContainsKey(calendar)))
        {
            FluentCalendarPlans.Write(context, calendar, item, (days, year), (classes, layer));
            return;
        }

        var state = Forms.CalendarPosts.State(calendar);
        context.Plan.Literal($"<div data-aioros-calendar class=\"{classes}\"><input type=\"hidden\" name=\"f");
        FluentCalendarPlans.State(context, calendar, new SlotSpec(Runtime.Slots.FluentCalendarFields.StateKind) { Values = [state] });
        context.Plan.Literal($"\" value=\"{CssValues.Encode(state)}\">{layer}<div class=\"ch\">");
        Navigation(context, header, "hb", CssValues.Encode(header?.Content?.ToString()));
        context.Plan.Literal("<span class=\"cn\">");
        Navigation(context, RangeParts.Part<Button>(item, "PART_PreviousButton"), "nb", Up);
        Navigation(context, RangeParts.Part<Button>(item, "PART_NextButton"), "nb", Down);
        context.Plan.Literal("</span></div>");
        View(context, days, month, true);
        View(context, year, !month, false);
        context.Plan.Literal(Layered);
    }

    /// <summary>The end of the calendar item's box and of its grid opened by <see cref="Layer"/>, then of the calendar's.</summary>
    internal const string Layered = "</div></div></div>";

    /// <summary>
    /// Opens the calendar item's box, with the fill the template binds to it, and its grid, as Fluent lays them out
    /// (<c>Calendar.xaml</c>, <c>CalendarItem.xaml</c>): the template's root stack panel is centered in the calendar and
    /// clips it, so the item is no wider than the calendar and no wider than its content, centered when the calendar is
    /// wider; the item's grid is 294 px wide at least, and Avalonia arranges a stretched element whose minimum exceeds its
    /// slot centered over the slot (<c>Layoutable.ArrangeCore</c>), so in a narrower calendar the grid overflows on both
    /// sides and the root clips it.
    /// </summary>
    internal static string Layer(HtmlContext context, Calendar calendar)
    {
        var fill = new StringBuilder();
        BoxStyles.Fill(fill, calendar.Background, calendar.BorderBrush, calendar.BorderThickness, calendar.CornerRadius, default);
        return $"<div class=\"{context.Sheet.Class("ci", fill)}\"><div class=\"cg\">";
    }

    internal static void Navigation(HtmlContext context, Button? button, string name, string content, SlotSpec? press = null, IPlanNode? disabled = null)
    {
        if (button is null)
        {
            return;
        }

        context.Plan.Literal("<button type=\"submit\" name=\"_btn\" value=\"");
        if (press is null)
        {
            context.Button(button);
        }
        else
        {
            var command = Forms.ButtonCommands.Mark(button);
            context.Plan.Id(press, button: true, command: command, fixedId: context.Fields.Add(button, button: true, command: command));
        }

        context.Plan.Literal($"|\" class=\"{name}\"");
        if (disabled is null)
        {
            context.Plan.Literal(RangeParts.Disabled(button));
        }
        else
        {
            context.Plan.Add(disabled);
        }

        context.Plan.Literal($"{(name == "nb" ? " aria-hidden=\"true\" tabindex=\"-1\"" : string.Empty)}>{content}</button>");
    }

    internal static void View(HtmlContext context, Grid view, bool shown, bool month)
    {
        var cells = view.Children.OfType<Button>().OrderBy(Grid.GetRow).ThenBy(Grid.GetColumn).ToList();
        context.Plan.Literal(shown ? "<table>" : "<table hidden>");
        if (shown && month)
        {
            Titles(context, view);
        }

        context.Plan.Literal("<tbody>");
        var stop = shown && month ? ThemedCalendarWriters.Stop([.. cells.OfType<CalendarDayButton>()]) : null;
        foreach (var row in cells.GroupBy(Grid.GetRow))
        {
            context.Plan.Literal("<tr>");
            foreach (var cell in row)
            {
                Cell(context, cell, shown, month ? cell == stop : cell.Classes.Contains(":selected"));
            }

            context.Plan.Literal("</tr>");
        }

        context.Plan.Literal("</tbody></table>");
    }

    internal static void Titles(HtmlContext context, Grid view)
    {
        var html = new StringBuilder("<thead><tr>");
        foreach (var title in view.Children.Where(child => child is not Button && Grid.GetRow(child) == 0).OrderBy(Grid.GetColumn))
        {
            var text = title switch
            {
                TextBlock block => block.Text,
                ContentControl control => control.Content?.ToString(),
                _ => title.DataContext?.ToString(),
            };
            html.Append(CultureInfo.InvariantCulture, $"<th>{CssValues.Encode(text)}</th>");
        }

        context.Plan.Literal(html.Append("</tr></thead>").ToString());
    }

    /// <summary>
    /// A cell: its states as classes on its <c>&lt;td&gt;</c> and its button, the one tab stop of the shown view (SSR-212's
    /// roving tab stop) or out of the tab sequence; a day outside the display range blank, as <c>CalendarItem</c> sets its
    /// button's <c>Opacity</c> to 0 (RANGES-179), with no other state, as the states it leaves on that button are the ones
    /// an earlier month gave it (RANGES-180).
    /// </summary>
    private static void Cell(HtmlContext context, Button cell, bool shown, bool stop)
    {
        if (!shown)
        {
            context.Plan.Literal("<td><button type=\"submit\" name=\"_btn\" value=\"");
            context.Button(cell);
            context.Plan.Literal("|\" tabindex=\"-1\"></button></td>");
            return;
        }

        var states = cell.Opacity == 0 ? "z" : string.Join(' ', CellStates.Where(state => cell.Classes.Contains(state.Pseudo)).Select(state => state.Class));
        var classes = states.Length == 0 ? string.Empty : $" class=\"{states}\"";
        var selected = cell.Classes.Contains(":selected") ? " aria-selected=\"true\"" : string.Empty;
        context.Plan.Literal($"<td{classes}{selected}><button type=\"submit\" name=\"_btn\" value=\"");
        context.Button(cell);
        var hidden = cell.IsVisible && cell.IsHitTestVisible ? string.Empty : " aria-hidden=\"true\"";
        context.Plan.Literal($"|\"{(stop ? string.Empty : " tabindex=\"-1\"")}{RangeParts.Disabled(cell)}{hidden}>{CssValues.Encode(cell.Content?.ToString())}</button></td>");
    }

    private static string CalendarClass(StyleSheet sheet, Calendar calendar, CalendarItem item, bool month, bool headerEnabled)
    {
        string Resource(string key, string fallback) => RangeParts.Resource(calendar, key, fallback);
        var foreground = RangeParts.Color(calendar.Foreground);
        var accent = Resource("SystemAccentColor", "#0078d7");
        var today = Resource("CalendarViewTodayForeground", "#ffffff");
        var size = CssValues.Px(calendar.FontSize);
        var header = headerEnabled ? foreground : Resource("CalendarViewWeekDayForegroundDisabled", foreground);
        var layer = RangeParts.Color(RangeParts.Part<Border>(item, "BackgroundLayer")?.Background);
        var css = new StringBuilder();
        css.Append(CultureInfo.InvariantCulture, $"{{color:{foreground};display:flex;flex-direction:column;align-items:center;overflow:clip}}$>.ci{{display:flex;flex-direction:column;max-width:100%}}$ .cg{{align-self:center;flex:none;width:100%;min-width:294px}}$ .ch{{display:flex;align-items:center;height:40px;padding-left:12px;font-size:{size};color:{header}}}");
        css.Append("$ button{all:unset;box-sizing:border-box}$ button:focus-visible{outline:2px solid currentColor;outline-offset:-2px}$ .hb{flex:1;align-self:stretch;display:flex;align-items:center}$ .hb:disabled{cursor:default}");
        css.Append("$ .cn{display:flex;opacity:.8}$ .nb{display:flex}$ table{border-collapse:collapse;border-spacing:0;table-layout:fixed}$ td button{display:flex;align-items:center;justify-content:center;width:100%;height:100%}");
        css.Append(CultureInfo.InvariantCulture, $"$ td button:hover{{box-shadow:inset 0 0 0 2px {Resource("CalendarViewHoverBorderBrush", foreground)}}}$ td button:active{{box-shadow:inset 0 0 0 2px {Resource("CalendarViewPressedBorderBrush", foreground)}}}");
        css.Append(CultureInfo.InvariantCulture, $"$ th{{height:38px;padding:0;font-size:12px;font-weight:400;text-align:center}}$ tbody{{background:{layer}}}");
        css.Append(CultureInfo.InvariantCulture, $"$ td{{width:{(month ? "42px" : "73.5px")};height:{(month ? "42px" : "96.67px")};padding:1px;background-clip:content-box;text-align:center;font-size:{size};color:{Resource("CalendarViewCalendarItemForeground", foreground)}}}");
        css.Append(CultureInfo.InvariantCulture, $"$ td.o{{background-color:{Resource("CalendarViewOutOfScopeBackground", "transparent")};color:{Resource("CalendarViewOutOfScopeForeground", foreground)}}}");
        css.Append(CultureInfo.InvariantCulture, $"$ td.b{{color:{Resource("CalendarViewBlackoutForeground", foreground)};text-decoration:line-through}}");
        css.Append(CultureInfo.InvariantCulture, $"$ td.t{{background-color:{accent};color:{today};font-weight:600}}$ td.z{{background-color:transparent}}$ td.z button{{visibility:hidden}}");
        css.Append(month
            ? $"$ td.s{{outline:2px solid {Resource("CalendarViewSelectedBorderBrush", accent)};outline-offset:-3px}}"
            : $"$ td.s{{background-color:{accent};color:{today};font-weight:600}}");
        var name = "ca" + CssValues.Hash(css.ToString());
        sheet.AddRule(name, "." + name + css.ToString().Replace("$", "." + name, StringComparison.Ordinal) + "\n");
        return name;
    }
}

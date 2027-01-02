using System.Globalization;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Calendar = Avalonia.Controls.Calendar;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A Fluent calendar whose shown month or selection is bound, or the page's own state (RANGES-193), planned as Avalonia lays out its month for each render
/// (ENGINE-965): its hidden field's state, its header's caption and its six weeks of day buttons are slots computed with
/// date arithmetic (<see cref="Runtime.Slots.FluentMonths"/>), its navigation buttons and its hidden year view written as
/// <see cref="CalendarWriters"/> writes them, a display range blanking the days outside it and disabling the buttons that
/// would leave it (RANGES-180). One the plan cannot follow (a bound month it cannot read, blackout days, another view or
/// selection mode) fails the plan with its reason.
/// </summary>
internal static class FluentCalendarPlans
{
    public static void Write(HtmlContext context, Calendar calendar, CalendarItem item, (Grid Days, Grid Year) views, (string Classes, string Layer) look)
    {
        var cells = views.Days.Children.OfType<CalendarDayButton>().OrderBy(Grid.GetRow).ThenBy(Grid.GetColumn).ToList();
        if (Spec(context, calendar, cells) is not { } spec)
        {
            return;
        }

        context.Plan.Literal($"<div data-aioros-calendar class=\"{look.Classes}\"><input type=\"hidden\" name=\"f");
        var parts = spec.Path!.Split('|');
        State(context, calendar, Runtime.Slots.LocalPaths.TryRead(parts[0], out _)
            ? new SlotSpec(Runtime.Slots.FluentCalendarFields.LocalStateKind, parts[0], parts[1])
            : spec with { Kind = Runtime.Slots.FluentCalendarFields.StateKind });
        context.Plan.Literal("\" value=\"");
        context.Plan.Add(Value(spec));
        context.Plan.Literal($"\">{look.Layer}<div class=\"ch\">");
        var day = Day(context, calendar, spec);
        Header(context, item, spec, day);
        context.Plan.Literal("<table>");
        CalendarWriters.Titles(context, views.Days);
        context.Plan.Literal("<tbody>");
        Weeks(context, cells, spec, day);
        context.Plan.Literal("</tbody></table>");
        CalendarWriters.View(context, views.Year, false, false);
        context.Plan.Literal(CalendarWriters.Layered);
    }

    /// <summary>
    /// Whether the plan lays out the calendar's month itself: a month view selecting one day or none, with no blackout days,
    /// the calendar whose shown month and selected day, bound by nothing, are the page's own state (RANGES-193).
    /// </summary>
    public static bool Follows(Calendar calendar) =>
        calendar.DisplayMode == CalendarMode.Month && calendar.SelectionMode == CalendarSelectionMode.SingleDate && calendar.BlackoutDates.Count == 0
        && calendar.DisplayDateStart is null && calendar.DisplayDateEnd is null;

    /// <summary>The slot of the calendar's month, or nothing when the plan cannot follow it, which then fails with its reason.</summary>
    private static SlotSpec? Spec(HtmlContext context, Calendar calendar, List<CalendarDayButton> cells)
    {
        if (calendar.DisplayMode != CalendarMode.Month || calendar.SelectionMode is not (CalendarSelectionMode.SingleDate or CalendarSelectionMode.None)
            || calendar.BlackoutDates.Count > 0 || cells.Count != 42)
        {
            context.Plan.Fail("a Calendar with a bound SelectedDate or DisplayDate that shows blackout days, a year or a range of days");
            return null;
        }

        if (Path(context, calendar, Calendar.DisplayDateProperty) is not { } display || Path(context, calendar, Calendar.SelectedDateProperty) is not { } selected || display.Length == 0
            || Path(context, calendar, Calendar.DisplayDateStartProperty) is not { } start || Path(context, calendar, Calendar.DisplayDateEndProperty) is not { } end)
        {
            context.Plan.Fail("a Calendar whose bound SelectedDate, DisplayDate or display range the plan cannot follow, or whose shown month is not bound");
            return null;
        }

        return new SlotSpec("calendar", $"{display}|{selected}|{start}|{end}", "fluent-state")
        {
            Values =
            [
                ((int)calendar.FirstDayOfWeek).ToString(CultureInfo.InvariantCulture), calendar.IsTodayHighlighted ? "1" : "0", Runtime.Slots.FluentMonths.Kept(calendar.DisplayDate),
                Runtime.Slots.FluentMonths.Kept(calendar.SelectedDate), RangeParts.Disabled(calendar), Runtime.Slots.FluentMonths.Kept(calendar.DisplayDateStart), Runtime.Slots.FluentMonths.Kept(calendar.DisplayDateEnd),
            ],
        };
    }

    /// <summary>
    /// The header button with the caption computed for each render, and the previous and next buttons, whose presses the
    /// plan runs when it runs a day's (RANGES-178).
    /// </summary>
    private static void Header(HtmlContext context, CalendarItem item, SlotSpec spec, SlotSpec? day)
    {
        if (RangeParts.Part<Button>(item, "PART_HeaderButton") is { } header)
        {
            context.Plan.Literal("<button type=\"submit\" name=\"_btn\" value=\"");
            context.Button(header);
            context.Plan.Literal($"|\" class=\"hb\"{RangeParts.Disabled(header)}>");
            context.Plan.Add(Value(spec with { Argument = "fluent-caption" }));
            context.Plan.Literal("</button>");
        }

        context.Plan.Literal("<span class=\"cn\">");
        CalendarWriters.Navigation(context, RangeParts.Part<Button>(item, "PART_PreviousButton"), "nb", CalendarWriters.Up, Step(day, "-1"), Value(spec with { Argument = "fluent-previous" }, raw: true));
        CalendarWriters.Navigation(context, RangeParts.Part<Button>(item, "PART_NextButton"), "nb", CalendarWriters.Down, Step(day, "1"), Value(spec with { Argument = "fluent-next" }, raw: true));
        context.Plan.Literal("</span></div>");
    }

    /// <summary>
    /// Writes the id of the calendar's hidden field, described as the state the plan answers a post on only as it wrote it
    /// (<see cref="FluentCalendarFields"/>): a calendar's own given its slot, one the plan does not compute the state it wrote.
    /// </summary>
    public static void State(HtmlContext context, Calendar calendar, SlotSpec state) =>
        context.Plan.Id(context.Plan.Planning ? state : null, fixedId: context.Fields.Add(calendar), overlaid: context.Opener is not null);

    /// <summary>
    /// A day's press, planned as Avalonia selects a day in <c>SingleDate</c> mode when both the shown month and the selected
    /// day are written back to the model and no display range keeps the shown month inside it; nothing otherwise, so the
    /// engine answers the press (RANGES-180).
    /// </summary>
    private static SlotSpec? Day(HtmlContext context, Calendar calendar, SlotSpec spec) =>
        calendar.SelectionMode == CalendarSelectionMode.SingleDate && spec.Values[4].Length == 0 && spec.Path!.EndsWith("||", StringComparison.Ordinal) && spec.Values[5].Length == 0 && spec.Values[6].Length == 0
        && Forms.FieldSpecs.Written(context.Plan, calendar, Calendar.DisplayDateProperty) is { } display
        && Forms.FieldSpecs.Written(context.Plan, calendar, Calendar.SelectedDateProperty) is { } selected
            ? new SlotSpec(Runtime.Slots.FluentCalendarFields.DayKind, $"{display}|{selected}")
            : null;

    private static SlotSpec? Step(SlotSpec? day, string months) =>
        day?.Path is { } paths ? new SlotSpec(Runtime.Slots.FluentCalendarFields.StepKind, paths.Split('|')[0]) { Values = [months] } : null;

    /// <summary>The six weeks, each day's button numbered with the buttons as the engine numbers the day buttons it writes.</summary>
    private static void Weeks(HtmlContext context, List<CalendarDayButton> cells, SlotSpec spec, SlotSpec? field)
    {
        var command = Forms.ButtonCommands.Mark(cells[0]);
        cells.ForEach(cell => context.Fields.Add(cell, button: true, command: command));
        var open = new SlotSpec("calendar", null, "fluent-open");
        var week = open with { Argument = "fluent-week" };
        var days = new RepeatNode(Slots.Getter(week), [Value(open, raw: true), new IdNode { Field = field, Button = true, Command = command }, Value(open with { Argument = "fluent-close" }, raw: true)]) { Source = week };
        var weeks = spec with { Argument = "fluent-weeks" };
        context.Plan.Add(new RepeatNode(Slots.Getter(weeks), [new LiteralNode("<tr>"), days, new LiteralNode("</tr>")]) { Source = weeks });
    }

    private static ValueNode Value(SlotSpec spec, bool raw = false) => new(Slots.Getter(spec), Raw: raw) { Source = spec };

    /// <summary>The path a bound date reads from the scope, an empty one for a date the page sets, or nothing for one the plan cannot read.</summary>
    private static string? Path(HtmlContext context, Calendar calendar, global::Avalonia.AvaloniaProperty property) =>
        !LocalBindings.IsBound(calendar, property) ? context.Plan.BoundPath(calendar, property) is { } local && Runtime.Slots.LocalPaths.TryRead(local, out _) ? local : string.Empty
        : context.Plan.BoundPath(calendar, property) is { } path && !path.StartsWith('^') ? path
        : null;
}

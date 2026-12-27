using System.Globalization;
using Aioros.Runtime.Rendering;

namespace Aioros.Runtime.Slots;

/// <summary>
/// The month a Fluent calendar shows, planned for each render (ENGINE-965): the state its hidden field keeps as the
/// engine writes it, its caption in the culture's year and month pattern, as Avalonia's header button shows it, and its
/// six weeks from the first day Avalonia shows (<see cref="CalendarMonths.FirstShown"/>), each day a posting button marked
/// as another month's, today or selected, the selected day of the month (else today, else its first day) the view's one
/// tab stop, as the calendar's day buttons are. A calendar slot (<see cref="CalendarMonths"/>) whose part is
/// <c>fluent-state</c>, <c>fluent-caption</c> or <c>fluent-weeks</c>: its path holds the shown month's and the
/// selection's paths (<c>Month|Day</c>), either empty when the page sets it; its values the first day of the week,
/// whether today is highlighted, the dates the page sets and the days' <c>disabled</c> attribute. A day's markup is
/// split around its button's number (<c>fluent-open</c>, <c>fluent-close</c>), in the week a <c>fluent-week</c> slot repeats.
/// A display range (the path's third and fourth parts, the values' sixth and seventh), bound after the shown date as a
/// page's attributes set them, moves a shown date of an earlier or later month to its start or end, as
/// <c>Calendar.OnDisplayDateStartChanged</c> and <c>OnDisplayDateEndChanged</c> compare their months,
/// blanks the days outside it and disables the previous and next buttons that would leave it (<c>fluent-previous</c>,
/// <c>fluent-next</c>), as Avalonia's <c>CalendarItem</c> does (RANGES-180).
/// </summary>
public static class FluentMonths
{
    private const string Day = "yyyy-MM-dd";

    public static ValueGetter Getter(SlotSpec spec, MemberPaths paths)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(paths);
        switch (spec.Argument)
        {
            case "fluent-week":
                return static week => week;
            case "fluent-open":
                return static day => ((FluentDay)day!).Open;
            case "fluent-close":
                return static day => ((FluentDay)day!).Close;
        }

        var parts = (spec.Path ?? "|").Split('|');
        var display = Read(parts[0], spec.Values[2], paths);
        var selected = Read(parts[1], spec.Values[3], paths);
        var start = Read(parts.ElementAtOrDefault(2) ?? string.Empty, spec.Values.ElementAtOrDefault(5) ?? string.Empty, paths);
        var end = Read(parts.ElementAtOrDefault(3) ?? string.Empty, spec.Values.ElementAtOrDefault(6) ?? string.Empty, paths);
        var first = (DayOfWeek)int.Parse(spec.Values[0], CultureInfo.InvariantCulture);
        var today = spec.Values[1] == "1";
        var disabled = spec.Values[4];
        FluentMonth Of(object? scope)
        {
            var day = (selected(scope) as DateTime?)?.Date;
            var range = Range(start(scope) as DateTime?, end(scope) as DateTime?, day);
            var shown = Shown(display(scope));
            return new FluentMonth(FirstOf(shown) < FirstOf(range.Start) ? range.Start : FirstOf(shown) > FirstOf(range.End) ? range.End : shown, day, range);
        }

        return spec.Argument switch
        {
            "fluent-state" => scope => State(Of(scope)),
            "fluent-caption" => scope => Of(scope).Shown.ToString("Y", CultureInfo.CurrentCulture.DateTimeFormat),
            "fluent-weeks" => scope => Weeks(scope, Of(scope), (first, today, disabled)),
            "fluent-previous" => scope => disabled.Length > 0 || !Before(Of(scope)) ? " disabled" : string.Empty,
            "fluent-next" => scope => disabled.Length > 0 || !After(Of(scope)) ? " disabled" : string.Empty,
            _ => throw new InvalidOperationException($"Unknown Fluent calendar part '{spec.Argument}'."),
        };
    }

    /// <summary>
    /// The days the calendar shows, as Avalonia's <c>DisplayDateRangeStart</c> and <c>DisplayDateRangeEnd</c> give them, widened
    /// to a selected day outside them as <c>OnDisplayDateStartChanged</c> and <c>OnDisplayDateEndChanged</c> coerce them.
    /// </summary>
    private static (DateTime Start, DateTime End) Range(DateTime? start, DateTime? end, DateTime? selected)
    {
        var (from, to) = (start?.Date ?? DateTime.MinValue, end?.Date ?? DateTime.MaxValue.Date);
        return (selected < from ? selected.Value : from, selected > to ? selected.Value : to);
    }

    private static string State(FluentMonth month) =>
        string.Create(CultureInfo.InvariantCulture, $"{month.Shown.ToString(Day, CultureInfo.InvariantCulture)}|Month|||{month.Selected?.ToString(Day, CultureInfo.InvariantCulture)}");

    /// <summary>Whether the range starts before the shown month's first day, as <c>SetMonthModePreviousButton</c> enables its button.</summary>
    private static bool Before(FluentMonth month) => month.Range.Start < FirstOf(month.Shown);

    /// <summary>Whether the range reaches the next month's first day, as <c>SetMonthModeNextButton</c> enables its button, never past the last month.</summary>
    private static bool After(FluentMonth month) =>
        month.Shown is not { Year: 9999, Month: 12 } && month.Range.End >= FirstOf(month.Shown).AddMonths(1);

    private static DateTime FirstOf(DateTime date) => new(date.Year, date.Month, 1, 0, 0, 0, date.Kind);

    /// <summary>A date the page sets, as the slot keeps it, or an empty text for none.</summary>
    public static string Kept(DateTime? date) => date?.ToString(Day, CultureInfo.InvariantCulture) ?? string.Empty;

    private static ValueGetter Read(string path, string kept, MemberPaths paths)
    {
        if (path.Length > 0)
        {
            return paths.Getter(path);
        }

        object? value = kept.Length == 0 ? null : DateTime.ParseExact(kept, Day, CultureInfo.InvariantCulture);
        return _ => value;
    }

    internal static DateTime Shown(object? value) => value is DateTime date ? date.Date : DateTime.Today;

    private static List<List<FluentDay>> Weeks(object? owner, FluentMonth month, (DayOfWeek First, bool Highlighted, string Disabled) look)
    {
        var (first, highlighted, disabled) = look;
        var (display, selected, range) = month;
        var start = CalendarMonths.FirstShown(display, first);
        bool InMonth(DateTime date) => date.Month == display.Month && date.Year == display.Year;
        bool Outside(DateTime date) => date < range.Start || date > range.End;
        var days = Enumerable.Range(0, 42).Select(offset => start.AddDays(offset)).ToList();
        var shown = disabled.Length > 0 ? [] : days.Where(date => InMonth(date) && !Outside(date)).ToList();
        var stop = shown.Cast<DateTime?>().FirstOrDefault(date => date == selected) ?? shown.Cast<DateTime?>().FirstOrDefault(date => highlighted && date == DateTime.Today) ?? shown.Cast<DateTime?>().FirstOrDefault();
        return [.. days.Chunk(7).Select(week => week.Select(date => Outside(date)
            ? Of(owner, date, (false, false, false, false), " disabled", "z")
            : Of(owner, date, (!InMonth(date), highlighted && date == DateTime.Today, date == selected, date == stop), disabled, null)).ToList())];
    }

    private static FluentDay Of(object? owner, DateTime date, (bool Other, bool Today, bool Chosen, bool Stop) state, string disabled, string? blank)
    {
        var (other, today, chosen, stop) = state;
        var states = blank ?? string.Join(' ', new[] { other ? "o" : null, today ? "t" : null, chosen ? "s" : null }.OfType<string>());
        var open = $"<td{(states.Length == 0 ? string.Empty : $" class=\"{states}\"")}{(chosen ? " aria-selected=\"true\"" : string.Empty)}><button type=\"submit\" name=\"_btn\" value=\"";
        var close = $"|\"{(stop ? string.Empty : " tabindex=\"-1\"")}{disabled}>{date.Day.ToString(CultureInfo.CurrentCulture)}</button></td>";
        return new FluentDay(open, close, date, other, owner);
    }
}

/// <summary>The month a planned Fluent calendar shows, kept inside its display range, its selected day and the range.</summary>
internal sealed record FluentMonth(DateTime Shown, DateTime? Selected, (DateTime Start, DateTime End) Range);

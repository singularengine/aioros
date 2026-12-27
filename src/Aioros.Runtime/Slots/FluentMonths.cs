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
        var first = (DayOfWeek)int.Parse(spec.Values[0], CultureInfo.InvariantCulture);
        var today = spec.Values[1] == "1";
        var disabled = spec.Values[4];
        return spec.Argument switch
        {
            "fluent-state" => scope => string.Create(CultureInfo.InvariantCulture, $"{Shown(display(scope)).ToString(Day, CultureInfo.InvariantCulture)}|Month|||{(selected(scope) is DateTime day ? day.Date.ToString(Day, CultureInfo.InvariantCulture) : string.Empty)}"),
            "fluent-caption" => scope => Shown(display(scope)).ToString("Y", CultureInfo.CurrentCulture.DateTimeFormat),
            "fluent-weeks" => scope => Weeks(scope, Shown(display(scope)), (selected(scope) as DateTime?)?.Date, (first, today, disabled)),
            _ => throw new InvalidOperationException($"Unknown Fluent calendar part '{spec.Argument}'."),
        };
    }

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

    private static List<List<FluentDay>> Weeks(object? owner, DateTime display, DateTime? selected, (DayOfWeek First, bool Highlighted, string Disabled) look)
    {
        var (first, highlighted, disabled) = look;
        var start = CalendarMonths.FirstShown(display, first);
        bool InMonth(DateTime date) => date.Month == display.Month && date.Year == display.Year;
        var days = Enumerable.Range(0, 42).Select(offset => start.AddDays(offset)).ToList();
        var shown = disabled.Length > 0 ? [] : days.Where(InMonth).ToList();
        var stop = shown.Cast<DateTime?>().FirstOrDefault(date => date == selected) ?? shown.Cast<DateTime?>().FirstOrDefault(date => highlighted && date == DateTime.Today) ?? shown.Cast<DateTime?>().FirstOrDefault();
        return [.. days.Chunk(7).Select(week => week.Select(date => Of(owner, date, (!InMonth(date), highlighted && date == DateTime.Today, date == selected, date == stop), disabled)).ToList())];
    }

    private static FluentDay Of(object? owner, DateTime date, (bool Other, bool Today, bool Chosen, bool Stop) state, string disabled)
    {
        var (other, today, chosen, stop) = state;
        var states = string.Join(' ', new[] { other ? "o" : null, today ? "t" : null, chosen ? "s" : null }.OfType<string>());
        var open = $"<td{(states.Length == 0 ? string.Empty : $" class=\"{states}\"")}{(chosen ? " aria-selected=\"true\"" : string.Empty)}><button type=\"submit\" name=\"_btn\" value=\"";
        var close = $"|\"{(stop ? string.Empty : " tabindex=\"-1\"")}{disabled}>{date.Day.ToString(CultureInfo.CurrentCulture)}</button></td>";
        return new FluentDay(open, close, date, other, owner);
    }
}

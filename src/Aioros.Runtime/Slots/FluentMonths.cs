using System.Globalization;
using System.Text;
using Aioros.Runtime.Rendering;

namespace Aioros.Runtime.Slots;

/// <summary>
/// The month a Fluent calendar shows, planned for each render (ENGINE-965): its caption in the culture's year and month
/// pattern, as Avalonia's header button shows it, and its six weeks from the first day Avalonia shows
/// (<see cref="CalendarMonths.FirstShown"/>), each day marked as another month's, today or selected, as the calendar's
/// day buttons are. A calendar slot (<see cref="CalendarMonths"/>) whose part is <c>fluent-caption</c> or <c>fluent-days</c>: its path holds the shown month's and the selection's paths (<c>Month|Day</c>), either empty
/// when the page sets it; its values the first day of the week, whether today is highlighted, and the values it sets.
/// </summary>
public static class FluentMonths
{
    private const string Day = "yyyy-MM-dd";

    public static ValueGetter Getter(SlotSpec spec, MemberPaths paths)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(paths);
        var parts = (spec.Path ?? "|").Split('|');
        var display = Read(parts[0], spec.Values[2], paths);
        var selected = Read(parts[1], spec.Values[3], paths);
        var first = (DayOfWeek)int.Parse(spec.Values[0], CultureInfo.InvariantCulture);
        var today = spec.Values[1] == "1";
        return spec.Argument switch
        {
            "fluent-caption" => scope => Shown(display(scope)).ToString("Y", CultureInfo.CurrentCulture.DateTimeFormat),
            "fluent-days" => scope => Days(Shown(display(scope)), selected(scope) as DateTime?, first, today),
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

    private static DateTime Shown(object? value) => value is DateTime date ? date.Date : DateTime.Today;

    private static string Days(DateTime display, DateTime? selected, DayOfWeek first, bool highlighted)
    {
        var start = CalendarMonths.FirstShown(display, first);
        var html = new StringBuilder("<tbody>");
        for (var week = 0; week < 6; week++)
        {
            html.Append("<tr>");
            for (var day = 0; day < 7; day++)
            {
                Cell(html, start.AddDays((week * 7) + day), display, selected, highlighted);
            }

            html.Append("</tr>");
        }

        return html.Append("</tbody>").ToString();
    }

    private static void Cell(StringBuilder html, DateTime date, DateTime display, DateTime? selected, bool highlighted)
    {
        var chosen = selected?.Date == date;
        var states = string.Join(' ', new[]
        {
            date.Month != display.Month || date.Year != display.Year ? "o" : null,
            highlighted && date == DateTime.Today ? "t" : null,
            chosen ? "s" : null,
        }.OfType<string>());
        html.Append(states.Length == 0 ? "<td" : $"<td class=\"{states}\"");
        html.Append(chosen ? " aria-selected=\"true\">" : ">");
        html.Append(date.Day.ToString(CultureInfo.CurrentCulture)).Append("</td>");
    }
}

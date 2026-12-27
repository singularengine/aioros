using System.Globalization;
using Aioros.Runtime.Rendering;

namespace Aioros.Runtime.Slots;

/// <summary>
/// The posted fields of a Fluent calendar whose shown month and selected day are bound (RANGES-177): its hidden field,
/// which binds nothing and is answered by the plan only when it names what the plan writes for the model, as ASP.NET
/// Web Forms raised a calendar's change only for a post whose view state named the month it showed; and its day buttons,
/// whose press selects the day and, for a day of another month, shows that month from its first day, as Avalonia's
/// <c>CalendarItem</c> and <c>Calendar.OnDayClick</c> do, each date of no kind, as the dates of Avalonia's day buttons
/// are; and its previous and next buttons, whose press shows the month before or after from its first day, as
/// Avalonia's <c>Calendar.OnPreviousClick</c> and <c>Calendar.OnNextClick</c> do, nothing when that month is past the
/// calendar's years (RANGES-178). A field's path holds the shown month's and the selected day's paths (<c>Month|Day</c>) and its values the
/// calendar slot's (<see cref="FluentMonths"/>); a calendar the plan does not compute keeps the state it wrote as its
/// only value.
/// </summary>
public static class FluentCalendarFields
{
    /// <summary>The kind of the hidden field naming what the calendar shows.</summary>
    public const string StateKind = "calendar-state";

    /// <summary>The kind of a day button's press.</summary>
    public const string DayKind = "calendar-day";

    /// <summary>The kind of a previous or next button's press, its value the months it moves the shown month by.</summary>
    public const string StepKind = "calendar-step";

    /// <summary>Whether a field of this kind is a calendar button's press the plan runs itself.</summary>
    internal static bool Presses(string kind) => kind is DayKind or StepKind;

    /// <summary>The hidden field's binding, which binds nothing: a post is answered only with the state the plan wrote (<see cref="Holds"/>).</summary>
    internal static readonly FieldBinding Kept = static (_, _) => { };

    /// <summary>Whether the posted state is the one the plan writes for the calendar in this scope.</summary>
    internal static bool Holds(SlotSpec field, object? scope, string? value, MemberPaths paths) =>
        value is null || value == (field.Argument is null ? field.Values[0] : FluentMonths.Getter(field with { Kind = "calendar" }, paths)(scope) as string);

    /// <summary>The paths a day's press writes: the shown month's and the selected day's.</summary>
    internal static IEnumerable<string> Written(SlotSpec field) => (field.Path ?? string.Empty).Split('|').Where(static path => path.Length > 0);

    /// <summary>A day's press (<see cref="Day"/>) or a previous or next button's (<see cref="Step"/>).</summary>
    internal static FieldCommand Command(SlotSpec field, MemberPaths paths) => field.Kind == StepKind ? Step(field, paths) : Day(field, paths);

    /// <summary>A previous or next button's press: the shown month moved by its months, from its first day.</summary>
    private static FieldCommand Step(SlotSpec field, MemberPaths paths)
    {
        var (shown, display) = (paths.Getter(field.Path!), paths.Setter(field.Path!));
        var months = int.Parse(field.Values[0], CultureInfo.InvariantCulture);
        return new FieldCommand(static _ => null, (scope, _) =>
        {
            var from = FluentMonths.Shown(shown(scope));
            var month = (from.Year * 12) + from.Month - 1 + months;
            if (month is >= 12 and < 120000)
            {
                display(scope, new DateTime(month / 12, (month % 12) + 1, 1, 0, 0, 0, DateTimeKind.Unspecified));
            }

            return ValueTask.CompletedTask;
        });
    }

    /// <summary>A day's press: the day selected, then, for another month's day, that month shown from its first day.</summary>
    internal static FieldCommand Day(SlotSpec field, MemberPaths paths)
    {
        var parts = field.Path!.Split('|');
        var (display, selected) = (paths.Setter(parts[0]), paths.Setter(parts[1]));
        return new FieldCommand(static _ => null, (scope, _) =>
        {
            var day = (FluentDay)scope!;
            selected(day.Owner, DateTime.SpecifyKind(day.Date, DateTimeKind.Unspecified));
            if (day.Other)
            {
                display(day.Owner, new DateTime(day.Date.Year, day.Date.Month, 1, 0, 0, 0, DateTimeKind.Unspecified));
            }

            return ValueTask.CompletedTask;
        });
    }
}

/// <summary>A shown day of a planned Fluent calendar: its markup around its button's number, its date, whether it is another month's, and the scope its calendar was written in.</summary>
internal sealed record FluentDay(string Open, string Close, DateTime Date, bool Other, object? Owner);

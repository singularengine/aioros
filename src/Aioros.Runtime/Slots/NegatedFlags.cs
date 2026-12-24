using System.Globalization;

namespace Aioros.Runtime.Slots;

/// <summary>
/// A <c>bool</c> state bound through Avalonia's logical not (<c>{Binding !Path}</c>, <c>{Binding !!Path}</c>, the path
/// written with its negations): read as the control shows it, and written back two way as Avalonia's
/// <c>LogicalNotNode</c> writes it, each <c>!</c> negating the state, the source's setter converting the <c>bool</c>.
/// </summary>
public static class NegatedFlags
{
    /// <summary>Whether a path is written with negations.</summary>
    public static bool Negates(string? path) => path is ['!', ..];

    /// <summary>The path of the member the negations read.</summary>
    public static string Source(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.TrimStart('!');
    }

    /// <summary>
    /// The state a negated path shows: the value converted as the logical not converts it and negated once per
    /// <c>!</c>, a value it cannot convert leaving the property's default, <paramref name="fallback"/>.
    /// </summary>
    public static Func<object?, bool> Shown(string path, MemberPaths paths, bool fallback)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var source = Source(path);
        var odd = (path.Length - source.Length) % 2 == 1;
        var get = paths.Getter(source);
        return scope => Logical(get(scope)) is { } logical ? logical != odd : fallback;
    }

    /// <summary>The write back of a new state through a negated path: the state negated once per <c>!</c>, set on the member.</summary>
    public static Action<object?, bool> Writer(string path, MemberPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var source = Source(path);
        var odd = (path.Length - source.Length) % 2 == 1;
        var set = paths.Setter(source);
        return (scope, state) => set(scope, state != odd);
    }

    /// <summary>
    /// A two-way state's binding through a negated path, as Avalonia writes it: the new state, when there is one (a null
    /// converts to no <c>bool</c>), written back only when it differs from the state shown.
    /// </summary>
    public static Action<object?, bool?> Binding(string path, MemberPaths paths)
    {
        var shown = Shown(path, paths, fallback: false);
        var write = Writer(path, paths);
        return (scope, state) =>
        {
            if (state is { } on && on != shown(scope))
            {
                write(scope, on);
            }
        };
    }

    /// <summary>A value converted to <c>bool</c> as the logical not converts it: a <c>bool</c>, a text <c>bool.TryParse</c> reads, or <c>Convert.ToBoolean</c>; none when it cannot.</summary>
    public static bool? Logical(object? value) => value switch
    {
        bool flag => flag,
        string text => bool.TryParse(text, out var parsed) ? parsed : null,
        _ => Converted(value),
    };

    private static bool? Converted(object? value)
    {
        try
        {
            return Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        }
        catch (Exception exception) when (exception is InvalidCastException or FormatException)
        {
            return null;
        }
    }
}

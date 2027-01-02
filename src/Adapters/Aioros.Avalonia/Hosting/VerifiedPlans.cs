using System.Buffers;
using System.Collections.Immutable;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Compiles a page twice, as Avalonia renders it and as a plan, and keeps the plan only when it writes the same bytes
/// the same style sheet and the same keyed styles for the models it was compiled with; otherwise Avalonia's render with the plan's failure.
/// Both compiles write the entrances the page's transitions were in the middle of when it was shown (an overlay open from
/// the start, entering), settled once before the first, so the second does not find them already landed. Both read the
/// page's streams at the same instant: Avalonia's stream bindings are renewed before the check, so they show what each
/// stream gives as it is subscribed now, as the plan reads it, and a check during which a stream gives a value is made
/// again, up to <see cref="Attempts"/> times (<see cref="StreamBindings"/>).
/// </summary>
internal static class VerifiedPlans
{
    /// <summary>How many times a check is made while the page's streams give values during it.</summary>
    private const int Attempts = 3;

    public static CompiledPage Compile(Window window, Control root, ImmutableArray<object?> models, Control? viewError)
    {
        var attempt = 1;
        while (true)
        {
            using var streams = StreamBindings.Renew(window);
            var page = Checked(window, root, models, viewError);
            if (attempt++ == Attempts || !streams.Changed)
            {
                return page;
            }
        }
    }

    private static CompiledPage Checked(Window window, Control root, ImmutableArray<object?> models, Control? viewError)
    {
        var entrances = Html.Looks.Entrances.Settle(window);
        var hidden = !window.IsVisible;
        var literal = HtmlCompiler.Compile(window, root, models, planning: false, entrances: entrances);
        if (hidden && window.IsVisible)
        {
            literal = HtmlCompiler.Compile(window, root, models, planning: false, entrances: entrances);
        }

        CompiledPage planned;
        try
        {
            planned = HtmlCompiler.Compile(window, root, models, planning: true, viewError, entrances: entrances);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            var (thrown, thrownAt) = error is PlanCompileException known ? (known.Message, known.At) : ("writing its plan threw " + PlanCompileException.Thrown(error), null);
            return literal with { Failure = thrown, FailureAt = thrownAt, Failures = [new PlanFailure(thrown, thrownAt)] };
        }

        if (!planned.Reusable)
        {
            return literal with { Failure = planned.Failure, FailureAt = planned.FailureAt, Failures = planned.Failures };
        }

        if (Verified(literal, planned, models) is not { } reason)
        {
            return planned;
        }

        var failure = "the compiled plan does not reproduce the Avalonia render: " + reason.Text;
        var place = reason.At is { } at ? Placed(window, root, models, entrances, at) : null;
        return literal with { Failure = failure, FailureAt = place, Failures = [new PlanFailure(failure, place)] };
    }

    /// <summary>
    /// The place in the app's XAML of the element whose output holds a character of Avalonia's render, from the marks of a
    /// design render of the page (<see cref="DesignMarks"/>), which writes the same body with them added.
    /// </summary>
    private static SourcePosition? Placed(Window window, Control root, ImmutableArray<object?> models, ImmutableDictionary<Control, string> entrances, int at)
    {
        var designed = HtmlCompiler.Compile(window, root, models, planning: false, entrances: entrances, design: true);
        var body = new ArrayBufferWriter<byte>();
        using (StateSeals.Use(null))
        {
            designed.Plan.RenderBody(body, models);
        }

        return DesignMarks.At(System.Text.Encoding.UTF8.GetString(body.WrittenSpan), at);
    }

    internal static (string Text, int? At)? Verified(CompiledPage literal, CompiledPage planned, ImmutableArray<object?> models)
    {
        try
        {
            return Mismatch(literal, planned, models);
        }
        catch (PlanMissException miss)
        {
            return (miss.Message, null);
        }
    }

    private static (string Text, int? At)? Mismatch(CompiledPage literal, CompiledPage planned, ImmutableArray<object?> models)
    {
        var expected = new ArrayBufferWriter<byte>();
        var actual = new ArrayBufferWriter<byte>();
        var (written, contributed) = (new PageStyles(), new PageStyles());
        using (StateSeals.Use(null))
        {
            literal.Plan.RenderBody(expected, models, styles: written);
            planned.Plan.RenderBody(actual, models, styles: contributed);
        }

        var at = expected.WrittenSpan.CommonPrefixLength(actual.WrittenSpan);
        if (at < expected.WrittenCount || at < actual.WrittenCount)
        {
            var offset = System.Text.Encoding.UTF8.GetCharCount(expected.WrittenSpan[..at]);
            var where = RenderDifferences.Describe(System.Text.Encoding.UTF8.GetString(expected.WrittenSpan), System.Text.Encoding.UTF8.GetString(actual.WrittenSpan), offset, literal.Css, planned.Css);
            return ($"{where} differs from Avalonia's at byte {at}: Avalonia wrote \"{Excerpt(expected.WrittenSpan, at)}\" and the plan \"{Excerpt(actual.WrittenSpan, at)}\"", offset);
        }

        if (!written.All.SequenceEqual(contributed.All))
        {
            return ($"the page's keyed styles differ: Avalonia contributed {string.Join(", ", written.All.Select(static style => style.Key))} and the plan {string.Join(", ", contributed.All.Select(static style => style.Key))}", null);
        }

        var rules = planned.Css.Split('\n').ToHashSet(StringComparer.Ordinal);
        var body = System.Text.Encoding.UTF8.GetString(expected.WrittenSpan);
        return literal.Css.Split('\n').FirstOrDefault(rule => !rules.Contains(rule) && !Unused(body, rule)) is { } missing ? ($"the plan's style sheet lacks \"{missing}\"", Named(body, missing)) : null;
    }

    /// <summary>
    /// Whether a rule of Avalonia's sheet styles no element of its render: a class rule whose class the body never names (a
    /// look a writer computed for a part it then wrote otherwise), which the plan's sheet may leave out with the same page.
    /// </summary>
    private static bool Unused(string body, string rule) =>
        rule.StartsWith('.') && rule.Skip(1).TakeWhile(static c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').Any() && Named(body, rule) is null;

    /// <summary>Where Avalonia's render first names the class a rule of its sheet is for, or nothing when no element names it.</summary>
    private static int? Named(string body, string rule)
    {
        var name = rule.StartsWith('.') ? new string([.. rule.Skip(1).TakeWhile(static c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')]) : string.Empty;
        var at = name.Length == 0 ? -1 : body.IndexOf(name, StringComparison.Ordinal);
        return at < 0 ? null : at;
    }

    private static string Excerpt(ReadOnlySpan<byte> html, int at)
    {
        var start = Math.Max(0, at - 40);
        return System.Text.Encoding.UTF8.GetString(html[start..Math.Min(html.Length, at + 60)]);
    }
}

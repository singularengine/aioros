using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A text's inlines a converter builds from the model (the lab's Docket turns a diff into runs and classed spans), as one
/// slot that runs the converter and writes what it gives: each inline as its kind and classes and the values its code sets
/// on it name it (its shape), with the element and the CSS class the compiled page's text wrote for an inline of that
/// shape, the styles its classes select included. A shape the compiled page never held is answered by the engine, as a
/// learned value the plan did not hold is; an inline the slot cannot write (an embedded control, a link) fails the plan.
/// </summary>
internal static class BoundInlines
{
    private const char Field = '\u001f';
    private const char Entry = '\u001e';

    private static readonly AvaloniaProperty[] Shaping =
    [
        TextElement.FontSizeProperty, TextElement.FontWeightProperty, TextElement.FontStyleProperty, TextElement.FontFamilyProperty,
        TextElement.FontStretchProperty, TextElement.ForegroundProperty, TextElement.BackgroundProperty, Inline.TextDecorationsProperty,
        Inline.BaselineAlignmentProperty,
    ];

    /// <summary>Whether the text's inlines are bound to the model, which this slot writes.</summary>
    public static bool Bound(TextBlock text) => LocalBindings.IsBound(text, TextBlock.InlinesProperty);

    public static void Write(HtmlContext context, TextBlock text, Func<Inline, (string Tag, string Class)> look)
    {
        var plan = context.Plan;
        plan.Follow(text, TextBlock.InlinesProperty);
        if (BoundConverters.Of(plan, text, TextBlock.InlinesProperty) is not ({ } getter, { } source))
        {
            plan.Fail($"{text.GetType().Name}.Inlines is bound without a converter the plan can rebuild, which the plan cannot write");
            return;
        }

        var looks = new Dictionary<string, (string Tag, string Class)>(StringComparer.Ordinal);
        if (getter(plan.Scope) is not InlineCollection fresh || text.Inlines is not { } realized || Learn(fresh, realized, look, looks) is not null)
        {
            plan.Fail($"{text.GetType().Name}.Inlines is bound through a converter whose inlines {(text.Inlines is null ? "the text does not show" : "the plan cannot write")}");
            return;
        }

        var spec = new SlotSpec("inlines", null, string.Join(Entry, looks.Select(pair => string.Join(Field, pair.Key, pair.Value.Tag, pair.Value.Class))));
        plan.Add(new ValueNode(getter, Formatter(spec.Argument), Raw: true) { Source = source, FormatSpec = spec });
    }

    private static string? Learn(IEnumerable<Inline> fresh, InlineCollection realized, Func<Inline, (string Tag, string Class)> look, Dictionary<string, (string Tag, string Class)> looks)
    {
        var made = fresh.ToList();
        if (made.Count != realized.Count)
        {
            return "count";
        }

        for (var index = 0; index < made.Count; index++)
        {
            var (from, to) = (made[index], realized[index]);
            if (from.GetType() != to.GetType() || from is InlineUIContainer || LinkAddresses.Links(to) || from is not (Run or Span or LineBreak))
            {
                return "kind";
            }

            if (from is LineBreak)
            {
                continue;
            }

            if (Shape(from) is not { } shape)
            {
                return "shape";
            }

            looks[shape] = look(to);
            if (from is Span span && Learn(span.Inlines, ((Span)to).Inlines, look, looks) is { } inner)
            {
                return inner;
            }
        }

        return null;
    }

    /// <summary>The formatter of the slot: the converted inlines written from the looks its argument names, each shape the compiled page held.</summary>
    public static ValueFormatter Formatter(string? argument)
    {
        var looks = (argument ?? string.Empty).Split(Entry, StringSplitOptions.RemoveEmptyEntries).Select(entry => entry.Split(Field))
            .Where(fields => fields.Length == 3).ToFrozenDictionary(fields => fields[0], fields => (Tag: fields[1], Class: fields[2]), StringComparer.Ordinal);
        return value =>
        {
            var html = new StringBuilder();
            if (value is IEnumerable<Inline> inlines)
            {
                Append(html, inlines, looks);
            }

            return html.ToString();
        };
    }

    private static void Append(StringBuilder html, IEnumerable<Inline> inlines, FrozenDictionary<string, (string Tag, string Class)> looks)
    {
        foreach (var inline in inlines)
        {
            Append(html, inline, looks);
        }
    }

    private static void Append(StringBuilder html, Inline inline, FrozenDictionary<string, (string Tag, string Class)> looks)
    {
        if (inline is LineBreak)
        {
            html.Append("<br>");
            return;
        }

        if (inline is not (Run or Span) || Shape(inline) is not { } shape || !looks.TryGetValue(shape, out var look))
        {
            throw new PlanMissException($"an inline ({inline.GetType().Name}) of a shape the compiled page did not hold");
        }

        var tag = look.Tag.Length == 0 && look.Class.Length > 0 ? "span" : look.Tag;
        html.Append(Opening(tag, look.Class));
        if (inline is Run run)
        {
            html.Append(CssValues.Encode(run.Text));
        }
        else
        {
            Append(html, ((Span)inline).Inlines, looks);
        }

        html.Append(tag.Length == 0 ? string.Empty : $"</{tag}>");
    }

    private static string Opening(string tag, string classes) =>
        tag.Length == 0 ? string.Empty : classes.Length == 0 ? $"<{tag}>" : $"<{tag} class=\"{classes}\">";

    /// <summary>
    /// An inline's kind, classes and the values its own code set on it, which name the look the compiled page wrote for it;
    /// nothing when one of them is an object another thread owns (a brush of the app's resources), which only the engine reads.
    /// </summary>
    private static string? Shape(Inline inline)
    {
        var values = new List<string>();
        foreach (var property in Shaping.Where(inline.IsSet))
        {
            if (Describe(inline.GetValue(property)) is not { } described)
            {
                return null;
            }

            values.Add(property.Name + "=" + described);
        }

        return string.Join('|', inline.GetType().FullName, string.Join(' ', inline.Classes.Order(StringComparer.Ordinal)), string.Join(';', values));
    }

    private static string? Describe(object? value) => value switch
    {
        TextDecorationCollection decorations when Named(decorations) is { } name => name,
        TextDecorationCollection decorations => decorations.All(decoration => decoration.CheckAccess()) ? string.Join(',', decorations.Select(decoration => decoration.Location.ToString())) : null,
        AvaloniaObject owned when !owned.CheckAccess() => null,
        IBrush brush => CssValues.Brush(brush) ?? brush.GetType().Name,
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
    };

    /// <summary>Avalonia's shared decorations (<c>TextDecorations.Strikethrough</c>), named, since the thread that made them owns them.</summary>
    private static string? Named(TextDecorationCollection decorations) =>
        ReferenceEquals(decorations, TextDecorations.Underline) ? "Underline"
        : ReferenceEquals(decorations, TextDecorations.Strikethrough) ? "Strikethrough"
        : ReferenceEquals(decorations, TextDecorations.Overline) ? "Overline"
        : ReferenceEquals(decorations, TextDecorations.Baseline) ? "Baseline"
        : null;
}

using System.Globalization;
using System.Text;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

internal readonly record struct Frame(IBrush? Background, IBrush? Border, Thickness Thickness, CornerRadius Radius, Thickness Padding);

/// <summary>
/// The look of a text field as its control theme draws it: its border part's fill (transparent when the theme's is, so
/// the browser's own field background never shows), border, radius and box shadow at rest, and in each combination of
/// pointed at, focused and invalid (<c>aria-invalid</c>, the theme's <c>:error</c> look), resolved with the part's
/// transitions held and its transitions written as CSS ones.
/// </summary>
internal static partial class FieldLooks
{
    private static string LineHeight(TextBox field) => field.LineHeight is var line && !double.IsNaN(line) && line > 0 ? $"line-height:{CssValues.Px(line)};" : string.Empty;

    /// <summary>
    /// The field's classes and box style; <paramref name="framed"/>, those of the box that frames its <c>&lt;input&gt;</c>
    /// (TEXT-205), whose states are the input's (focused within, holding an invalid input) and which leaves the text's
    /// own classes (<see cref="Text"/>) to the input.
    /// </summary>
    public static (string Classes, StringBuilder Style) Classes(HtmlContext context, Control owner, ParentKind parent, TextBox field, Frame? frame, string? baseClass, bool framed = false)
    {
        ThemeLooks.ExpandTemplates(field);
        var part = Part<Border>(field, "PART_BorderElement");
        var states = States(owner, ":focus", ":focus");
        (IBrush? Background, IBrush? Border)? rest = null;
        var look = part is null ? null : StateLooks.Resolve(field, owner.IsEffectivelyEnabled ? states : [], () =>
        {
            rest ??= (part.Background, part.BorderBrush);
            return Snapshot(part, field.Foreground);
        });
        var normal = frame ?? (part is null
            ? new Frame(field.Background, field.BorderBrush, field.BorderThickness, field.CornerRadius, field.Padding)
            : new Frame(rest?.Background ?? part.Background, rest?.Border ?? part.BorderBrush, part.BorderThickness, part.CornerRadius, field.Padding));
        normal = frame is { } own && CssValues.Paint(own.Background) is null && part is not null ? own with { Background = rest?.Background ?? part.Background } : normal;
        var style = context.Box(owner, parent).Replace("overflow:clip;", string.Empty);
        BoxStyles.Font(style, field.FontSize, field.FontWeight, field.Foreground);
        style.Append(LineHeight(field));
        BoxStyles.Fill(style, normal.Background, normal.Border, normal.Thickness, normal.Radius, normal.Padding);
        style.Append(Rest(look, frame, normal));
        style.Append(part?.Transitions is { Count: > 0 } transitions && MotionStyles.TransitionList(transitions) is { } moves ? $"transition:{moves};" : string.Empty);
        var minHeight = context.Wrapped.Contains(owner) ? context.MinHeight(owner) : Math.Max(owner.MinHeight, field.MinHeight);
        style.Append(minHeight > 0 ? $"min-height:{CssValues.Px(minHeight)};" : string.Empty);
        style.Append(PartMinWidth(owner, field));
        style.Append(TextPlace(owner, field));
        var rules = StateRules(context, look, normal.Thickness, framed);
        return (CssValues.Join(baseClass, framed ? rules : CssValues.Join(rules, TextClass(context, field))), style);
    }

    /// <summary>
    /// The minimum width the field's template part keeps where its owner sets none of its own: an auto complete box's text
    /// box is at least <c>TextControlThemeMinWidth</c> wide (Fluent's <c>TextBox.xaml:106</c>), so the box is too, as Avalonia
    /// measures the template's root (TEXT-246), never past the owner's own maximum, which its <c>MeasureCore</c> clamps to.
    /// </summary>
    private static string PartMinWidth(Control owner, TextBox field) =>
        !ReferenceEquals(owner, field) && double.IsNaN(owner.Width) && field.MinWidth > owner.MinWidth && !LocalBindings.IsBound(owner, Layoutable.MinWidthProperty) && !LocalBindings.IsBound(owner, Layoutable.MaxWidthProperty)
            ? $"min-width:{CssValues.Px(Math.Min(field.MinWidth, owner.MaxWidth))};"
            : string.Empty;

    private static string StateRules(HtmlContext context, StateLook? look, Thickness thickness, bool framed) =>
        look is null ? string.Empty : context.Sheet.Rules(Rules(look, thickness).Select(rule => framed ? (Framing(rule.Selector), rule.Rule) : rule));

    /// <summary>
    /// Where a one-line field's text sits by its content alignment: Fluent's template aligns its <c>TextPresenter</c> by
    /// the box's <c>HorizontalContentAlignment</c> (<c>TextBox.xaml:180</c>), and the scroll viewer arranges its content no
    /// narrower than its viewport, so a centered or right aligned text is drawn there whatever its <c>TextAlignment</c>.
    /// </summary>
    private static string TextPlace(Control owner, TextBox field) => (Spun(owner) ? null : Placed(field)) ?? Aligned(field.TextAlignment);

    /// <summary>
    /// Whether a number box is as wide as its text and its spinner: not stretched across a bounded room and no wider at
    /// least than its spinner panel, two <c>RepeatButton</c>s of <c>MinWidth="34"</c> (<c>ButtonSpinner.xaml:95-127</c>),
    /// so its text has no room to be placed in.
    /// </summary>
    private static bool Spun(Control owner) =>
        owner is NumericUpDown { ShowButtonSpinner: true } box && double.IsNaN(box.Width) && box.MinWidth <= 68
        && (box.HorizontalAlignment != HorizontalAlignment.Stretch || Writers.MeasureRoom.Unbounded(box, horizontal: true));

    private static string? Placed(TextBox field) => field is { AcceptsReturn: false } ? field.HorizontalContentAlignment switch
    {
        HorizontalAlignment.Center => "text-align:center;",
        HorizontalAlignment.Right => "text-align:end;",
        _ => null,
    } : null;

    private static string Aligned(TextAlignment alignment) => alignment switch
    {
        TextAlignment.Center => "text-align:center;",
        TextAlignment.Left => "text-align:left;",
        TextAlignment.Right => "text-align:right;",
        TextAlignment.End => "text-align:end;",
        _ => string.Empty,
    };

    /// <summary>The classes of a field's text: its placeholder's and its selection's colors.</summary>
    public static string Text(HtmlContext context, TextBox field) => TextClass(context, field);

    private static string Framing(string selector) =>
        Focused().Replace(selector, ":focus-within").Replace("[aria-invalid=\"true\"]", ":has(>[aria-invalid=\"true\"])", StringComparison.Ordinal);

    [System.Text.RegularExpressions.GeneratedRegex(@":focus(?![-\w])")]
    private static partial System.Text.RegularExpressions.Regex Focused();

    /// <summary>The states of a field: pointed at, focused (<paramref name="focus"/>, as its theme names it), and invalid while it shows errors.</summary>
    public static List<WebState> States(Control owner, string focus, string selector)
    {
        List<WebState> states = [new(":pointerover", ":hover"), new(focus, selector)];
        if (Writers.OverlayWriters.Validates(owner))
        {
            states.Add(new(":error", "[aria-invalid=\"true\"]"));
        }

        return states;
    }

    /// <summary>What the rest look adds to the frame: a transparent fill written as such, and the part's box shadow.</summary>
    public static string Rest(StateLook? look, Frame? frame, Frame normal)
    {
        var css = new StringBuilder();
        css.Append(CssValues.Paint(normal.Background) is null ? "background:transparent;" : string.Empty);
        css.Append(frame is null && look?.Rest.GetValueOrDefault("box-shadow") is { } shadow and not "none" ? $"box-shadow:{shadow};" : string.Empty);
        return css.ToString();
    }

    public static Dictionary<string, string> Snapshot(Border part, IBrush? foreground) => new(StringComparer.Ordinal)
    {
        ["background"] = CssValues.Paint(part.Background) ?? "transparent",
        ["border-color"] = CssValues.Brush(part.BorderBrush) ?? "transparent",
        ["border-width"] = BoxStyles.Edges(part.BorderThickness),
        ["box-shadow"] = part.BoxShadow.Count == 0 ? "none" : BoxStyles.Shadow(part.BoxShadow),
        ["color"] = CssValues.Brush(foreground) ?? "inherit",
    };

    /// <summary>
    /// The state rules: a state that thickens the border (Fluent's focused field) draws the extra width as an inset shadow
    /// in the border's color, under the theme's own shadow, so the text does not move.
    /// </summary>
    public static IEnumerable<(string Selector, string Rule)> Rules(StateLook look, Thickness normal) => look.Rules.Select(rule =>
    {
        var css = new StringBuilder();
        var values = rule.Rule.ToDictionary(StringComparer.Ordinal);
        var shadows = new List<string>();
        if (values.Remove("border-width", out var width) && Inset(Parse(width), normal) is { } inset)
        {
            var color = values.GetValueOrDefault("border-color") ?? look.Rest["border-color"];
            shadows.AddRange(inset.Select(edge => $"inset {edge} {color}"));
        }

        if (values.Remove("box-shadow", out var shadow) && shadow != "none")
        {
            shadows.Add(shadow);
        }
        else if (shadows.Count > 0 && look.Rest["box-shadow"] != "none")
        {
            shadows.Add(look.Rest["box-shadow"]);
        }

        css.Append(string.Concat(values.Select(entry => $"{entry.Key}:{entry.Value};")));
        css.Append(shadows.Count > 0 ? $"box-shadow:{string.Join(',', shadows)};" : shadow == "none" ? "box-shadow:none;" : string.Empty);
        return (rule.Selector, css.ToString());
    });

    private static Thickness Parse(string edges)
    {
        var parts = edges.Split(' ').Select(edge => double.Parse(edge.AsSpan(0, edge.Length - 2), CultureInfo.InvariantCulture)).ToArray();
        return new Thickness(parts[3], parts[0], parts[1], parts[2]);
    }

    private static List<string>? Inset(Thickness state, Thickness normal)
    {
        var (top, right, bottom, left) = (state.Top - normal.Top, state.Right - normal.Right, state.Bottom - normal.Bottom, state.Left - normal.Left);
        if (top <= 0 && right <= 0 && bottom <= 0 && left <= 0)
        {
            return null;
        }

        if (new Thickness(left, top, right, bottom).IsUniform)
        {
            return [$"0 0 0 {CssValues.Px(top)}"];
        }

        List<string> edges = [];
        edges.AddRange(top > 0 ? [$"0 {CssValues.Px(top)} 0 0"] : []);
        edges.AddRange(right > 0 ? [$"-{CssValues.Px(right)} 0 0 0"] : []);
        edges.AddRange(bottom > 0 ? [$"0 -{CssValues.Px(bottom)} 0 0"] : []);
        edges.AddRange(left > 0 ? [$"{CssValues.Px(left)} 0 0 0"] : []);
        return edges;
    }

    private static string TextClass(HtmlContext context, TextBox field)
    {
        var rules = new StringBuilder();
        if (field.PlaceholderForeground is ISolidColorBrush placeholder)
        {
            var color = placeholder.Color;
            var alpha = color.A / 255.0 * placeholder.Opacity * (Part<TextBlock>(field, "PART_Placeholder")?.Opacity ?? 1);
            rules.Append(CultureInfo.InvariantCulture, $"::placeholder{{color:rgba({color.R},{color.G},{color.B},{CssValues.Num(alpha)})}}");
        }

        if (CssValues.Brush(field.SelectionBrush) is { } selection)
        {
            var foreground = CssValues.Brush(field.SelectionForegroundBrush) is { } text ? $";color:{text}" : string.Empty;
            rules.Append(CultureInfo.InvariantCulture, $"::selection{{background:{selection}{foreground}}}");
        }

        if (rules.Length == 0)
        {
            return string.Empty;
        }

        var css = rules.ToString();
        var name = "ph" + CssValues.Hash(css);
        context.Sheet.AddRule(name, $".{name}{css.Replace("}::", $"}}.{name}::", StringComparison.Ordinal)}\n");
        return name;
    }

    public static T? Part<T>(Visual root, string name)
        where T : Control =>
        root.GetVisualDescendants().OfType<T>().FirstOrDefault(descendant => descendant.Name == name);
}

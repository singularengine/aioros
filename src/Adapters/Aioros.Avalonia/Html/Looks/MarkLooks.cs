using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Vectors;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// The mark of a check box, a radio button or a switch as its control theme draws it, for a native input drawn with
/// <c>appearance:none</c>: its box (the theme's sized border: size, background, border, radius, box shadow), what is drawn
/// over it (a check glyph, a dot, a switch's knob) as an SVG background from the template's own shapes, and where the
/// content sits beside or above it, in every combination of the control's states.
/// </summary>
internal sealed record MarkLook(Size Size, StateLook States, string? Transition, double Gap, bool Above, Thickness Margin, double LineHeight, string? Color, bool NoOutline, double Height)
{
    /// <summary>The content's color in each combination of the control's states where a style changes it (<c>CheckBox:checked</c> setting <c>Foreground</c>, which the content inherits).</summary>
    public StateLook? Colors { get; init; }

    /// <summary>
    /// Whether the template holds the mark at its top apart from its content, as Fluent's check box and radio button hold
    /// theirs in a 32 px row, so a taller control keeps the mark there and centers only its content; a top-aligned part
    /// that also holds content presenters, as a toggle switch's holds its on and off texts, moves with them (BUTTONS-356).
    /// </summary>
    public bool Topped { get; init; }

    /// <summary>
    /// The vertical margins that make the parts beside the mark (a switch's on and off texts) span the rows of the panel that
    /// holds it, under content above the mark, where the panel's first row went into the gap below that content (BUTTONS-358).
    /// </summary>
    public Thickness Beside { get; init; }

    /// <summary>The top of the padding the label holds the content in, which the mark, outside the content's margin in the template, stands above.</summary>
    public double Inset { get; init; }
}

internal static class MarkLooks
{
    private const string Knobs = "PART_MovingKnobs";

    private static ImmutableDictionary<string, MarkLook?> _looks = ImmutableDictionary<string, MarkLook?>.Empty.WithComparers(StringComparer.Ordinal);

    public static void Clear() => _looks = _looks.Clear();

    /// <summary>
    /// The mark of a control as its theme draws it: from the whole template, or only from the part named
    /// <paramref name="mark"/> and what it holds (a choice card's indicator, beside the card's other sized parts). A control
    /// whose content is not a text is resolved each time, since where the mark stands depends on the size that content takes.
    /// </summary>
    public static MarkLook? Of(TemplatedControl control, IReadOnlyList<WebState> states, string? mark = null)
    {
        if (control is ContentControl { Content: not (null or string) })
        {
            return Resolve(control, states, mark);
        }

        var content = control is ContentControl { Content: not null };
        var key = $"{control.GetType().FullName}.{string.Join('.', control.Classes.Where(name => !name.StartsWith(':')))}.{control.IsEffectivelyEnabled}.{control.ActualThemeVariant}.{StyleContext.Own(control)}.{content}.{string.Join(',', states.Select(state => state.Pseudo))}.{mark}"
            + $".{BoxStyles.Edges(control.Padding)}|{BoxStyles.Edges(control.BorderThickness)}|{BoxStyles.Corners(control.CornerRadius)}|{CssValues.Paint(control.Background)}|{CssValues.Brush(control.BorderBrush)}|{CssValues.Brush(control.Foreground)}|{Measured(control)}|{StyleContext.Of(control)}";
        return ImmutableInterlocked.GetOrAdd(ref _looks, key, _ => Resolve(control, states, mark));
    }

    /// <summary>
    /// What the control's height is measured from, since a look reads where the mark stands in it: its own size and size
    /// limits, and its text where it can wrap within a width or holds a line break.
    /// </summary>
    private static string Measured(TemplatedControl control)
    {
        var sizes = string.Join(',', new[] { control.Width, control.MinWidth, control.MaxWidth, control.Height, control.MinHeight, control.MaxHeight }.Select(size => size.ToString(CultureInfo.InvariantCulture)));
        var bounded = !double.IsNaN(control.Width) || !double.IsPositiveInfinity(control.MaxWidth);
        var text = control is ContentControl { Content: string content } && (bounded || content.Contains('\n', StringComparison.Ordinal)) ? content : string.Empty;
        return $"{sizes}|{text}";
    }

    private static MarkLook? Resolve(TemplatedControl control, IReadOnlyList<WebState> states, string? mark)
    {
        ThemeLooks.ExpandTemplates(control);
        StateLooks.LayOut(control);
        var elements = Elements(control, mark);
        var placed = elements.Select(element => Placed(element, control)).Where(rect => rect.Width > 0 && rect.Height > 0).ToList();
        if (placed.Count == 0)
        {
            return null;
        }

        var rect = placed.Aggregate((union, next) => union.Union(next));
        var presenter = control.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault(part => part.Name == "PART_ContentPresenter");
        var (gap, above, margin) = Placement(control, presenter, rect);
        var look = StateLooks.Resolve(control, states, () => Snapshot(control, rect, mark));
        var transition = control is ToggleSwitch { KnobTransitions: { } moves } ? KnobTransition(moves) : null;
        var line = presenter?.GetValue(TextBlock.LineHeightProperty) is { } height and > 0 ? height : 0;
        var color = presenter is not null && InheritedValues.Own(presenter, ContentPresenter.ForegroundProperty) ? CssValues.Brush(presenter.Foreground) : null;
        var noOutline = FocusRings.Hidden(control);
        var colors = presenter is null || !InheritedValues.Own(presenter, ContentPresenter.ForegroundProperty) ? null : StateLooks.Resolve(control, states, () => new Dictionary<string, string>(StringComparer.Ordinal) { ["color"] = CssValues.Brush(presenter.Foreground) ?? "inherit" });
        var rest = colors is { Rules.Count: > 0 } ? colors.Rest["color"] : color;

        return new MarkLook(rect.Size, look, transition, gap, above, margin, line, rest, noOutline, above ? 0 : (2 * rect.Top) + rect.Height) { Colors = colors, Topped = Topped(elements[0], control), Beside = Beside(control, elements[0], rect, margin), Inset = Padding(control).Length > 0 ? control.Padding.Top : 0 };
    }

    /// <summary>The margins of the parts beside the mark from the mark's box and the space below it to the rows of its panel.</summary>
    private static Thickness Beside(TemplatedControl control, Control mark, Rect rect, Thickness margin) =>
        mark.GetVisualParent() is Control panel && panel != control && Rows(panel, control) is { Width: > 0 } rows
            ? new Thickness(0, rows.Top - rect.Top, 0, rect.Bottom + margin.Bottom - rows.Bottom)
            : new Thickness(0, margin.Top, 0, margin.Bottom);

    /// <summary>The rows a panel lays its children in: its box, or the room its children take with their margins where a control squeezed below them gave the panel less.</summary>
    private static Rect Rows(Control panel, TemplatedControl control) =>
        panel.GetVisualChildren().OfType<Control>().Where(static child => child.IsVisible)
            .Select(child => Placed(child, control).Inflate(child.Margin))
            .Aggregate(Placed(panel, control), static (union, next) => union.Union(next));

    private static bool Topped(Control mark, TemplatedControl control) =>
        mark.GetVisualAncestors().TakeWhile(ancestor => ancestor != control).OfType<Layoutable>()
            .Any(static ancestor => ancestor.VerticalAlignment == VerticalAlignment.Top && !ancestor.GetVisualDescendants().OfType<ContentPresenter>().Any());

    private static string? KnobTransition(global::Avalonia.Animation.Transitions moves) =>
        moves.OfType<global::Avalonia.Animation.TransitionBase>().FirstOrDefault(move => move.Property == Canvas.LeftProperty) is { } move
            ? $"background-position {CssValues.Ms(move.Duration)} {CssValues.Ease(move.Easing)} {CssValues.Ms(move.Delay)}"
            : null;

    /// <summary>
    /// The parts that draw the mark: the template's borders of a fixed size and its shapes, outside its content
    /// presenters; only the part named <paramref name="mark"/> and what it holds when it is given.
    /// </summary>
    private static List<Control> Elements(TemplatedControl control, string? mark) =>
        [.. (mark is null ? control.GetVisualDescendants() : control.GetVisualDescendants().OfType<Control>().Where(part => part.Name == mark).Take(1).SelectMany(part => part.GetVisualDescendants().Prepend(part))).OfType<Control>()
            .Where(element => element is Shape || (element is Border border && !double.IsNaN(border.Width) && !double.IsNaN(border.Height)))
            .Where(element => !InContent(element, control))];

    /// <summary>Whether a part is inside one of the control's content presenters, part of what it holds rather than of its mark.</summary>
    private static bool InContent(Visual element, Visual control) =>
        element.GetVisualAncestors().TakeWhile(ancestor => !ReferenceEquals(ancestor, control)).Any(ancestor => ancestor is ContentPresenter);

    private static Rect Placed(Visual element, Visual control) =>
        element.TransformToVisual(control) is { } matrix ? new Rect(element.Bounds.Size).TransformToAABB(matrix) : default;

    private static (double Gap, bool Above, Thickness Margin) Placement(TemplatedControl control, ContentPresenter? presenter, Rect rect)
    {
        var height = control.DesiredSize.Height - control.Margin.Top - control.Margin.Bottom;
        if (presenter is null || !presenter.IsVisible || presenter.Content is null || Placed(presenter, control) is not { Width: > 0 } content)
        {
            return (0, false, new Thickness(0, Math.Max(0, rect.Top), 0, Math.Max(0, height - rect.Bottom)));
        }

        if (content.Bottom <= rect.Top + 0.5)
        {
            return (rect.Top - content.Bottom, true, new Thickness(0, 0, 0, Math.Max(0, height - rect.Bottom)));
        }

        return (Math.Max(0, content.Left - rect.Right), false, default);
    }

    private static double Opacity(Visual element, Visual control)
    {
        var opacity = 1.0;
        for (var current = element; current is not null && !ReferenceEquals(current, control); current = current.GetVisualParent())
        {
            opacity *= current.IsVisible ? current.Opacity : 0;
        }

        return opacity;
    }

    private static Dictionary<string, string> Snapshot(TemplatedControl control, Rect rect, string? mark)
    {
        StateLooks.LayOut(control);
        var elements = Elements(control, mark).Where(element => Opacity(element, control) > 0).ToList();
        var box = elements.OfType<Border>().LastOrDefault(border => Near(Placed(border, control), rect));
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["background-color"] = CssValues.Brush(box?.Background) ?? "transparent",
            ["border-color"] = CssValues.Brush(box?.BorderBrush) ?? "transparent",
            ["border-width"] = box is null ? "0px" : BoxStyles.Edges(box.BorderThickness),
            ["border-radius"] = box is null ? "0px" : BoxStyles.Corners(box.CornerRadius),
            ["box-shadow"] = box is null || box.BoxShadow.Count == 0 ? "none" : BoxStyles.Shadow(box.BoxShadow),
        };
        var layers = Layers(control, rect, [.. elements.OfType<Shape>()]);
        values["background-image"] = layers.Count == 0 ? "none" : string.Join(',', layers.Select(layer => layer.Image));
        values["background-position"] = layers.Count == 0 ? "0px 0px" : string.Join(',', layers.Select(layer => layer.Position));
        values["background-size"] = layers.Count == 0 ? "auto" : string.Join(',', layers.Select(layer => layer.Size));
        return values;
    }

    /// <summary>
    /// What is drawn over the box, as background layers: a switch's knob on its own (placed where Avalonia's switch puts
    /// it, at its canvas's width when checked, so the move can transition), then the other shapes in the box's space.
    /// </summary>
    private static List<(string Image, string Position, string Size)> Layers(TemplatedControl control, Rect rect, List<Shape> shapes)
    {
        var knobs = control.GetVisualDescendants().OfType<Panel>().FirstOrDefault(panel => panel.Name == Knobs && !InContent(panel, control));
        List<Control> moving = knobs is null ? [] : [.. knobs.GetVisualDescendants().OfType<Control>().Where(part => part is Shape or Border && Opacity(part, control) > 0)];
        List<(string Image, string Position, string Size)> layers = [];
        if (knobs is not null && Knob(control, knobs, rect, moving) is { } knob)
        {
            layers.Add(knob);
        }

        var still = shapes.Where(shape => !moving.Contains(shape)).ToList();
        if (still.Count > 0 && DrawingSvg.Parts(still.Select(shape => ((Visual)shape, (shape.TransformToVisual(control) ?? Matrix.Identity) * Matrix.CreateTranslation(-rect.X, -rect.Y), Opacity(shape, control))), rect.Size) is { } glyph)
        {
            layers.Add((DrawingSvg.Url(glyph), "0px 0px", $"{CssValues.Px(rect.Width)} {CssValues.Px(rect.Height)}"));
        }

        return layers;
    }

    private static (string Image, string Position, string Size)? Knob(TemplatedControl control, Panel knobs, Rect rect, List<Control> moving)
    {
        if (moving.Count == 0 || knobs.TransformToVisual(control) is not { } toControl
            || DrawingSvg.Parts(moving.Select(shape => ((Visual)shape, shape.TransformToVisual(knobs) ?? Matrix.Identity, Opacity(shape, knobs))), knobs.Bounds.Size) is not { } knob)
        {
            return null;
        }

        var left = Canvas.GetLeft(knobs);
        var on = control.Classes.Contains(":checked") && knobs.GetVisualParent() is Visual canvas ? canvas.Bounds.Width : 0;
        var x = toControl.M31 - rect.X - (double.IsNaN(left) ? 0 : left) + on;
        return (DrawingSvg.Url(knob), $"{CssValues.Px(x)} {CssValues.Px(toControl.M32 - rect.Y)}", $"{CssValues.Px(knobs.Bounds.Width)} {CssValues.Px(knobs.Bounds.Height)}");
    }

    private static bool Near(Rect first, Rect second) =>
        Math.Abs(first.X - second.X) < 0.5 && Math.Abs(first.Y - second.Y) < 0.5 && Math.Abs(first.Width - second.Width) < 0.5 && Math.Abs(first.Height - second.Height) < 0.5;

    /// <summary>Whether the theme lays the control's content above its mark (Fluent's switch header) rather than beside it.</summary>
    public static bool ContentFirst(TemplatedControl control) => Of(control, States(control, ".tsr>input"))?.Above == true;

    /// <summary>
    /// The states of a check box, a radio button or a switch, on the label that holds the input drawing its mark: as the
    /// label's child, or anywhere inside it when <paramref name="direct"/> is false (a choice card's parts).
    /// </summary>
    public static IReadOnlyList<WebState> States(Control control, string input = "input", bool direct = true)
    {
        var held = (direct ? ">" : string.Empty) + input;
        if (!control.IsEffectivelyEnabled)
        {
            return [new(":checked", $":has({held}:checked)")];
        }

        List<WebState> states = [new(":pointerover", ":hover"), new(":pressed", ":active"), new(":checked", $":has({held}:checked)"), new(":focus-visible", $":has({held}:focus-visible)")];
        if (Writers.OverlayWriters.Validates(control))
        {
            states.Add(new(":error", $":has({held}[aria-invalid=\"true\"])"));
        }

        return states;
    }

    /// <summary>
    /// The class of the label that holds a mark's input: the input drawn as the theme draws the mark (rest and state rules
    /// targeting <paramref name="target"/>), and the label's own layout (the gap to the content, its line height and color)
    /// appended to <paramref name="style"/>; under content above the mark, the parts <paramref name="beside"/>
    /// the input (a switch's on and off texts) take its vertical margins, so they center on its box as Fluent centers
    /// both in one row, where the input's top margin went into the gap below the header (BUTTONS-355), over the rows of the
    /// mark's panel, so their own alignment places them as the template does (BUTTONS-358); <paramref name="content"/> places
    /// the content beside the mark as its presenter does, the mark keeping its own place (BUTTONS-357); null when the theme
    /// draws no mark the web can follow.
    /// </summary>
    public static string? Class(HtmlContext context, TemplatedControl control, StringBuilder style, string target = ">input", string input = "input", IReadOnlyList<WebState>? states = null, string? mark = null, StateLook? own = null, string? beside = null, string? content = null)
    {
        if (Of(control, states ?? States(control, input), mark) is not { } look)
        {
            return null;
        }

        var css = new StringBuilder();
        css.Append(CultureInfo.InvariantCulture, $".$${target}{{{InputCss(look)}}}");
        css.Append(Placing(look, target, beside, content));
        css.Append(look.States.Css("$$", target));
        css.Append(look.Colors?.Css("$$", string.Empty) ?? string.Empty);
        css.Append(own?.Css("$$", string.Empty) ?? string.Empty);
        css.Append(look.NoOutline || !control.IsEffectivelyEnabled ? string.Empty : $".$$:has(>{input}:focus-visible){{outline:2px solid;{FocusRings.Inside}}}");
        var name = "mk" + CssValues.Hash(css.ToString());
        context.Sheet.AddRule(name, css.ToString().Replace("$$", name, StringComparison.Ordinal) + "\n");
        style.Append(look.Above ? "display:inline-flex;flex-direction:column;align-items:flex-start;" : $"display:flex;flex-direction:row;align-items:{Across(content)};");
        style.Append(look.Gap > 0 ? $"gap:{CssValues.Px(look.Gap)};" : string.Empty);
        var height = Math.Max(context.MinHeight(control), look.Height);
        style.Append(height > 0 ? $"min-height:{CssValues.Px(height)};" : string.Empty);
        style.Append(look.LineHeight > 0 ? $"line-height:{CssValues.Px(look.LineHeight)};" : string.Empty);
        style.Append(look.Color is null ? string.Empty : $"color:{look.Color};");
        style.Append("cursor:pointer;user-select:none;");
        return name;
    }

    /// <summary>
    /// The frame a choice's template draws around its mark and its content (Fluent's <c>RootBorder</c>, bound to the
    /// choice's background, border and corners), appended to its label's style in each state, so a style giving the
    /// choice an outline and a checked fill draws it as Avalonia does (BUTTONS-301).
    /// </summary>
    public static StringBuilder Frame(TemplatedControl control, StringBuilder style)
    {
        if (control.GetVisualDescendants().OfType<Border>().FirstOrDefault(part => part.Name == "RootBorder") is not { } frame)
        {
            return style;
        }

        style.Append(CssValues.Brush(frame.Background) is { } fill and not "transparent" ? $"background:{fill};" : string.Empty);
        style.Append(frame.BorderThickness != default ? $"border-width:{BoxStyles.Edges(frame.BorderThickness)};border-style:solid;border-color:{CssValues.Brush(frame.BorderBrush) ?? "transparent"};" : string.Empty);
        style.Append(frame.CornerRadius != default ? $"border-radius:{BoxStyles.Corners(frame.CornerRadius)};" : string.Empty);
        return style;
    }

    /// <summary>The padding a style or a theme gives a choice around its content beside the mark, whose start the gap already holds (BUTTONS-301), and which places a content aligned to its top or its bottom (BUTTONS-357).</summary>
    public static string Padding(TemplatedControl control) =>
        control.Padding is var padding && (padding.Top, padding.Right, padding.Bottom) != (0, 0, 0)
            ? $"padding:{CssValues.Px(padding.Top)} {CssValues.Px(padding.Right)} {CssValues.Px(padding.Bottom)} 0;"
            : string.Empty;

    /// <summary>The content's alignment beside the mark: centered unless its presenter places it elsewhere.</summary>
    private static string Across(string? content) => content is null or "safe center" ? "center" : content;

    /// <summary>
    /// The rules that keep the mark and the parts beside it where the template puts them: the parts over the rows of the mark's
    /// panel under content above it, and the mark centered in its row when the content beside it is placed elsewhere.
    /// </summary>
    private static string Placing(MarkLook look, string target, string? beside, string? content) =>
        (beside is null || !look.Above ? string.Empty : $".$${beside}{{margin:{CssValues.Px(look.Beside.Top)} 0 {CssValues.Px(look.Beside.Bottom)} 0}}")
        + (Across(content) == "center" || look.Above || HeldAtTop(look) ? string.Empty : $".$${target}{{align-self:center}}");

    private static string Margin(MarkLook look) => HeldAtTop(look) ? Vertical(look) + ";align-self:flex-start" : Vertical(look);

    private static bool HeldAtTop(MarkLook look) => look is { Topped: true, Above: false, Height: > 0 };

    private static string Vertical(MarkLook look) => look switch
    {
        _ when HeldAtTop(look) => $"{CssValues.Px(((look.Height - look.Size.Height) / 2) - look.Inset)} 0 0 0",
        { Margin: var margin } when margin == default => "0",
        _ => $"{CssValues.Px(look.Margin.Top)} 0 {CssValues.Px(look.Margin.Bottom)} 0",
    };

    /// <summary>The CSS of the input that draws the mark: its size and its look at rest.</summary>
    public static string InputCss(MarkLook look) =>
        $"appearance:none;-webkit-appearance:none;display:inline-block;box-sizing:border-box;margin:{Margin(look)};flex:0 0 auto;width:{CssValues.Px(look.Size.Width)};height:{CssValues.Px(look.Size.Height)};border-style:solid;background-repeat:no-repeat;background-origin:border-box;cursor:inherit;"
        + string.Concat(look.States.Rest.Select(entry => $"{entry.Key}:{entry.Value};"))
        + (look.Transition is null ? string.Empty : $"transition:{look.Transition};")
        + (look.NoOutline ? "outline:none;" : string.Empty);
}

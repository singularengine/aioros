using System.Text;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html.Writers;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// Bound values written as the element's inline style, so each render writes the model's value: the size, the margin,
/// the opacity, a single rotate, scale, translate, skew or matrix transform or a bound render transform, a frame's
/// background, padding and corner radius, a box shape's fill (its background), the bound source of an image brush that
/// fills either, a border's shadow, and the text color
/// and size of text and of controls with text content. Every control's element takes its bound box values (its size,
/// limits, margin, opacity, layer, shadow and transform; <see cref="BoxValues"/>), and its class leaves those
/// declarations out; the frame and text values only where the writer's element is the control's frame and holds its
/// text (<see cref="IControlWriter.Looks"/>).
/// </summary>
internal static class BoundStyles
{
    /// <summary>
    /// The bound values of the control's box, which every element takes whatever writes it (<see cref="BoxValues"/>): its
    /// size and limits, margin, opacity, layer, shadow, transform, effects and place in its panel; not its frame, paint or
    /// text, which only a writer whose element is the control's frame writes (<see cref="IControlWriter.Looks"/>).
    /// </summary>
    public static List<InlineSlot> Box(Control control) =>
        [.. Slots(control).Where(static slot => Array.IndexOf(Boxed, slot.Name) >= 0), .. Effects(control), .. Panels.PanelPlacements.Slots(control)];

    private static readonly string[] Boxed = ["height", "width", "min-width", "max-width", "min-height", "max-height", "margin", "margin-inline", "opacity", "z-index", "box-shadow", "transform"];

    /// <summary>
    /// Whether a brush is bound to the model, through a binding or a multi-binding (ENGINE-960), or shown by a template part
    /// from its control's binding (<c>{TemplateBinding Background}</c>).
    /// </summary>
    public static bool Bound(Control control, AvaloniaProperty property) =>
        LocalBindings.Follows(control, property) || TemplateBindings.Bound(control, property) is not null;

    /// <summary>Whether the brush is written in the element's inline style: bound, or an image brush whose source is bound, so the element's class leaves it out.</summary>
    public static bool Inlined(Control control, AvaloniaProperty property) =>
        Bound(control, property) || (control.GetValue(property) is ImageBrush image && LocalBindings.IsBound(image, ImageBrush.SourceProperty)) || Stopped(control.GetValue(property) as IBrush);

    /// <summary>
    /// Whether a gradient's stops take their colors from the model (<c>&lt;GradientStop Color="{Binding Tint}"/&gt;</c>), so
    /// the gradient is written in the element's inline style with a slot for each bound color; its offsets and opacity are
    /// constants, and its spread pads, so each stop is one CSS stop.
    /// </summary>
    public static bool Stopped(IBrush? brush) =>
        brush is GradientBrush { SpreadMethod: GradientSpreadMethod.Pad, Opacity: 1 } gradient && gradient.GradientStops.Any(static stop => LocalBindings.IsBound(stop, GradientStop.ColorProperty))
        && !gradient.GradientStops.Any(static stop => LocalBindings.IsBound(stop, GradientStop.OffsetProperty));

    public static bool Opacity(Control control) => LocalBindings.IsBound(control, Visual.OpacityProperty);

    /// <summary>Whether the control's <c>ZIndex</c> is bound, by itself or its container's style, and written as its inline <c>z-index</c>.</summary>
    public static bool Layer(Control control) => LocalBindings.IsBound(control, Visual.ZIndexProperty);

    public static bool Margin(Control control) =>
        LocalBindings.IsBound(control, Layoutable.MarginProperty) && !BoxStyles.CentersByMaxWidth(control);

    public static bool Shadow(Control control) => control is Border && LocalBindings.IsBound(control, Border.BoxShadowProperty);

    public static bool Padding(Control control) => FramePart(control, Decorator.PaddingProperty, TemplatedControl.PaddingProperty) is { } property && LocalBindings.IsBound(control, property);

    public static bool Radius(Control control) => FramePart(control, Border.CornerRadiusProperty, TemplatedControl.CornerRadiusProperty) is { } property && LocalBindings.IsBound(control, property);

    public static bool Transform(Control control) => Transformed(control) is not null;

    public static bool Any(Control control) => Slots(control).Count > 0;

    /// <summary>Whether a bound brush on the control is written in its inline style, so the plan follows it.</summary>
    public static bool Paints(Control control, AvaloniaProperty property) =>
        (property == TextElement.ForegroundProperty && (Foreground(control) || Progress(control))) || (Background(control) is { } background && background == property) || (property == Border.BorderBrushProperty && control is Border);

    /// <summary>
    /// Whether the control is a progress bar written as a <c>&lt;progress&gt;</c> whose color the model gives (Waypoint's legs,
    /// each in its vessel's color): its class paints the value with the <c>--pf</c> its inline style holds, so every bar
    /// shares the class, as Avalonia's Fluent template paints <c>PART_Indicator</c> with the bar's <c>Foreground</c>.
    /// </summary>
    public static bool Progress(Control control) =>
        control is ProgressBar bar && Bound(bar, TextElement.ForegroundProperty) && !ThemeLooks.StyledTemplate(bar, typeof(ProgressBar)) && !Variants.LearnedValues.Learns(bar, TextElement.ForegroundProperty);

    /// <summary>The size of the box a bound background paints, which a gradient the model gives is laid over (its relative points in pixels), as <c>width,height</c>; nothing for a box of no known size.</summary>
    private static string? Painted(Control control) =>
        BoxStyles.Sized(control) is { Width: > 0, Height: > 0 } size ? $"{CssValues.Num(size.Width)},{CssValues.Num(size.Height)}" : null;

    public static List<InlineSlot> Slots(Control control)
    {
        var slots = new List<InlineSlot>();
        void Add(bool bound, string name, AvaloniaProperty? property, ValueFormat format, string suffix)
        {
            if (bound)
            {
                slots.Add(new InlineSlot(name, property, format, suffix));
            }
        }

        Add(LocalBindings.IsBound(control, Layoutable.HeightProperty), "height", Layoutable.HeightProperty, ValueFormat.CssNumber, "px");
        Add(LocalBindings.IsBound(control, Layoutable.WidthProperty), "width", Layoutable.WidthProperty, ValueFormat.CssNumber, "px");
        Add(LocalBindings.IsBound(control, Layoutable.MinWidthProperty), "min-width", Layoutable.MinWidthProperty, ValueFormat.CssNumber, "px");
        Add(LocalBindings.IsBound(control, Layoutable.MaxWidthProperty), "max-width", Layoutable.MaxWidthProperty, ValueFormat.CssNumber, "px");
        Add(LocalBindings.IsBound(control, Layoutable.MinHeightProperty), "min-height", Layoutable.MinHeightProperty, ValueFormat.CssNumber, "px");
        Add(LocalBindings.IsBound(control, Layoutable.MaxHeightProperty), "max-height", Layoutable.MaxHeightProperty, ValueFormat.CssNumber, "px");
        var background = Background(control);
        if (background is not null && Bound(control, background))
        {
            slots.Add(new InlineSlot("background", background, ValueFormat.Color, string.Empty) { Argument = Painted(control) });
        }

        if (background is not null && !Bound(control, background) && Stopped(control.GetValue(background) as IBrush))
        {
            slots.Add(new InlineSlot("background", null, ValueFormat.Color, string.Empty) { Target = (AvaloniaObject)control.GetValue(background)! });
        }

        if (background is not null && !Bound(control, background) && control.GetValue(background) is ImageBrush image && LocalBindings.IsBound(image, ImageBrush.SourceProperty))
        {
            slots.Add(new InlineSlot("background", ImageBrush.SourceProperty, ValueFormat.Image, ImageFills.Placement(image, default, BoxStyles.Sized(control))) { Target = image, Argument = Hosting.ImageVariant.Of(image, default, BoxStyles.Sized(control)).Query });
        }

        Add(Bound(control, TextElement.ForegroundProperty) && Foreground(control), "color", TextElement.ForegroundProperty, ValueFormat.Color, string.Empty);
        Add(Progress(control), "--pf", TextElement.ForegroundProperty, ValueFormat.Color, string.Empty);
        Add(control is Border && Bound(control, Border.BorderBrushProperty), "border-color", Border.BorderBrushProperty, ValueFormat.Color, string.Empty);
        Add(Margin(control), "margin", Layoutable.MarginProperty, ValueFormat.Thickness, string.Empty);
        Add(Margin(control), "margin-inline", Layoutable.MarginProperty, MirroredFlows.MarginFormat(control), string.Empty);
        Add(Opacity(control), "opacity", Visual.OpacityProperty, ValueFormat.CssNumber, string.Empty);
        Add(Layer(control), "z-index", Visual.ZIndexProperty, ValueFormat.CssNumber, string.Empty);
        Add(Shadow(control), "box-shadow", Border.BoxShadowProperty, ValueFormat.Shadow, string.Empty);
        var padding = FramePart(control, Decorator.PaddingProperty, TemplatedControl.PaddingProperty);
        Add(padding is not null && LocalBindings.IsBound(control, padding), "padding", padding, ValueFormat.Thickness, string.Empty);
        Add(padding is not null && LocalBindings.IsBound(control, padding), "padding-inline", padding, ValueFormat.InlineThickness, string.Empty);
        var radius = FramePart(control, Border.CornerRadiusProperty, TemplatedControl.CornerRadiusProperty);
        Add(radius is not null && LocalBindings.IsBound(control, radius), "border-radius", radius, ValueFormat.CornerRadius, string.Empty);
        Add(Transform(control), "transform", null, ValueFormat.Transform, string.Empty);
        slots.AddRange(Texts(control));
        slots.AddRange(Effects(control));
        slots.AddRange(Panels.PanelPlacements.Slots(control));
        slots.AddRange(Tracks(control));
        return slots;
    }

    /// <summary>
    /// The bound text size and line height: a text's or a text content's own, and those a panel binds for the texts it holds
    /// as the custom properties they read (<see cref="InheritedText"/>).
    /// </summary>
    private static IEnumerable<InlineSlot> Texts(Control control)
    {
        if (LocalBindings.IsBound(control, TextElement.FontSizeProperty) && (control is TextBlock || TextContent(control)))
        {
            yield return new InlineSlot("font-size", TextElement.FontSizeProperty, ValueFormat.CssNumber, "px");
        }
        else if (InheritedText.Holds(control, TextElement.FontSizeProperty))
        {
            yield return new InlineSlot(InheritedText.Name(TextElement.FontSizeProperty), TextElement.FontSizeProperty, ValueFormat.CssNumber, "px");
        }

        if (LocalBindings.IsBound(control, TextBlock.LineHeightProperty))
        {
            yield return new InlineSlot(control is TextBlock ? "line-height" : InheritedText.Name(TextBlock.LineHeightProperty), TextBlock.LineHeightProperty, ValueFormat.CssNumber, "px");
        }
    }

    /// <summary>A bound clip geometry as its clip path, and a blur's bound radius as the deviation its filter reads (<see cref="EffectStyles.BoundBlur"/>).</summary>
    private static IEnumerable<InlineSlot> Effects(Control control)
    {
        if (EffectStyles.BoundClip(control))
        {
            yield return new InlineSlot("clip-path", Visual.ClipProperty, ValueFormat.ClipPath, string.Empty);
        }

        if (control.Effect is BlurEffect blur && LocalBindings.IsBound(blur, BlurEffect.RadiusProperty))
        {
            yield return new InlineSlot(EffectStyles.BoundBlur, BlurEffect.RadiusProperty, ValueFormat.BlurSigma, "px") { Target = blur };
        }
    }

    /// <summary>A grid's bound row heights and column widths, each written as a custom property its tracks read (<see cref="Track"/>).</summary>
    private static IEnumerable<InlineSlot> Tracks(Control control) => control is Grid grid
        ? grid.RowDefinitions.Select((definition, index) => (definition, index)).Where(static row => LocalBindings.IsBound(row.definition, RowDefinition.HeightProperty))
            .Select(static row => new InlineSlot(Track("r", row.index), RowDefinition.HeightProperty, ValueFormat.Track, string.Empty) { Target = row.definition })
            .Concat(grid.ColumnDefinitions.Select((definition, index) => (definition, index)).Where(static column => LocalBindings.IsBound(column.definition, ColumnDefinition.WidthProperty))
                .Select(static column => new InlineSlot(Track("c", column.index), ColumnDefinition.WidthProperty, ValueFormat.Track, string.Empty) { Target = column.definition }))
        : [];

    /// <summary>The custom property of a grid's bound track: <c>--r3</c> for its fourth row, <c>--c0</c> for its first column.</summary>
    public static string Track(string axis, int index) => "--" + axis + CssValues.Num(index);

    /// <summary>The bound declarations of the control's whole box (its size, margin, opacity and transform), or of the rest, for a control whose whole box is an element of its own.</summary>
    public static List<InlineSlot> Outer(List<InlineSlot> slots, bool outer) =>
        [.. slots.Where(slot => (slot.Name is "height" or "width" or "min-width" or "max-width" or "min-height" or "max-height" or "opacity" or "transform" || slot.Name.StartsWith("margin", StringComparison.Ordinal)) == outer)];


    public static void Write(HtmlContext context, Control control, List<InlineSlot> slots)
    {
        var separator = string.Empty;
        foreach (var slot in slots)
        {
            if (slot.Property is { } property)
            {
                context.Plan.Literal(separator + slot.Name + ":");
                if (slot.Styled)
                {
                    context.Plan.StyledValue(control, property, slot.Format);
                }
                else
                {
                    context.Plan.Value(slot.Target ?? control, property, slot.Format, slot.Argument);
                }

                context.Plan.Literal(slot.Suffix);
            }
            else if (slot.Target is GradientBrush gradient)
            {
                WriteGradient(context, control, gradient, separator);
            }
            else
            {
                WriteTransform(context, control, separator);
            }

            separator = ";";
        }
    }

    /// <summary>A gradient whose stops the model colors, as the CSS gradient its class would hold, each bound stop's color a slot.</summary>
    private static void WriteGradient(HtmlContext context, Control control, GradientBrush brush, string separator)
    {
        if (CssGradients.Parts(brush, BoxStyles.Sized(control)) is not { } parts)
        {
            return;
        }

        context.Plan.Literal(separator + "background:" + parts.Open);
        var stops = brush.GradientStops.OrderBy(static stop => Math.Clamp(stop.Offset, 0, 1)).ToList();
        for (var index = 0; index < stops.Count; index++)
        {
            context.Plan.Literal(index == 0 ? string.Empty : ",");
            if (LocalBindings.IsBound(stops[index], GradientStop.ColorProperty) && !Unconverted(control, stops[index]))
            {
                context.Plan.Value(stops[index], GradientStop.ColorProperty, ValueFormat.Color);
            }
            else
            {
                context.Plan.Literal(CssValues.Color(parts.Stops[index].Color));
            }

            context.Plan.Literal($" {CssValues.Num(parts.Stops[index].Percent)}%");
        }

        context.Plan.Literal(")");
    }

    /// <summary>
    /// Whether the stop's color is bound, with no converter, to text (a postcard's <c>From="#f4a261"</c>), which Avalonia's
    /// binding does not turn into a <c>Color</c>: the stop keeps its default, transparent, whatever the model holds, as the
    /// desktop draws it, so the plan writes it as a constant.
    /// </summary>
    private static bool Unconverted(Control control, GradientStop stop) =>
        LocalBindings.Of(stop, GradientStop.ColorProperty) is { } binding && BindingFormats.Converter(binding) is null
        && binding is IDescription { Description: { } path } && path.All(static letter => char.IsLetterOrDigit(letter) || letter is '.' or '_')
        && PropertyPaths.Getter(path)(control.DataContext) is string;

    private static void WriteTransform(HtmlContext context, Control control, string separator)
    {
        if (Transformed(control) is not { } parts)
        {
            return;
        }

        var mirrored = MirroredFlows.Mirrored(control);
        context.Plan.Literal(separator + "transform:" + (mirrored ? "scale(-1,1) " : string.Empty));
        foreach (var part in parts)
        {
            context.Plan.Literal(part.Before);
            if (part.Target is { } target)
            {
                context.Plan.Value(target, part.Property!, part.Format);
            }
        }

        context.Plan.Literal(mirrored ? " scale(-1,1)" : string.Empty);
    }

    /// <summary>The control's class style without the declarations its inline style writes, so the class is the same whatever the model's value.</summary>
    public static StringBuilder Strip(StringBuilder style, List<InlineSlot> slots)
    {
        if (slots.Count == 0)
        {
            return style;
        }

        var names = slots.Select(slot => slot.Name).ToHashSet(StringComparer.Ordinal);
        var kept = new StringBuilder(style.Length);
        var css = style.ToString();
        var (start, depth) = (0, 0);
        for (var index = 0; index < css.Length; index++)
        {
            depth += css[index] switch { '(' => 1, ')' => -1, _ => 0 };
            if (css[index] != ';' || depth != 0)
            {
                continue;
            }

            var declaration = css[start..(index + 1)];
            var colon = declaration.IndexOf(':', StringComparison.Ordinal);
            if (colon < 0 || !names.Contains(declaration[..colon]))
            {
                kept.Append(declaration);
            }

            start = index + 1;
        }

        return kept.Append(css[start..]);
    }

    private static StyledProperty<IBrush?>? Background(Control control) => control switch
    {
        Border => Border.BackgroundProperty,
        Panel => Panel.BackgroundProperty,
        TextBlock => TextBlock.BackgroundProperty,
        Shape shape when ShapeWriters.FillsBox(shape) => Shape.FillProperty,
        TemplatedControl when Frames(control) => TemplatedControl.BackgroundProperty,
        _ => null,
    };

    private static bool Foreground(Control control) => control is TextBlock or Icon || TextContent(control);

    /// <summary>
    /// A rooted content control whose content is text written in its element (a control in its content writes its own
    /// color and size), so a bound text color or size inherits as Avalonia's inherited properties do.
    /// </summary>
    private static bool TextContent(Control control) =>
        control is ContentControl { Content: null or string } and not SplitButton && ControlWriters.For(control) is { Looks: true };

    /// <summary>A control whose element is its frame, carrying its background, border, padding and corner radius as Avalonia's template does.</summary>
    private static bool Frames(Control control) =>
        control is (Button or TextBox or ComboBox or CalendarDatePicker) and not (CheckBox or RadioButton or ToggleSwitch)
        && ControlWriters.For(control) is { Looks: true };

    private static AvaloniaProperty? FramePart(Control control, AvaloniaProperty border, AvaloniaProperty templated) => control switch
    {
        Border => border,
        Decorator when border == Decorator.PaddingProperty => border,
        ComboBox when templated == TemplatedControl.PaddingProperty => null,
        TemplatedControl when Frames(control) => templated,
        _ => null,
    };

    /// <summary>
    /// A render transform the model moves, as the CSS functions it is, each bound member a slot: the whole transform
    /// bound, or a rotation, scale, translation, skew, matrix or 3D rotation with a member bound, a 3D rotation as the
    /// perspective and rotations Avalonia composes (<c>Rotate3DTransform.Value</c>, MEDIA-45), or a group holding any of
    /// them (<see cref="Grouped"/>). Null when nothing is bound, or when a bound member has no CSS form (a rotation's
    /// center, a 3D rotation's depth or center).
    /// </summary>
    private static List<TransformPart>? Transformed(Control control)
    {
        if (LocalBindings.IsBound(control, Visual.RenderTransformProperty))
        {
            return [new(string.Empty, control, Visual.RenderTransformProperty, ValueFormat.Transform), new(string.Empty)];
        }

        return control.RenderTransform is Transform transform && Moved(transform) && Functions(transform) is { } functions ? [.. functions, new(string.Empty)] : null;
    }

    private static bool Moved(ITransform transform) => transform is TransformGroup group
        ? group.Children.Any(Moved)
        : transform is AvaloniaObject owner && Members(transform).Any(property => LocalBindings.IsBound(owner, property));

    /// <summary>
    /// A group as the CSS functions of its children, the last first, since Avalonia applies its children in their order
    /// (<c>TransformGroup.Value</c> multiplies them from the first) and CSS applies a list from its end; a child the model
    /// does not move is its constant matrix.
    /// </summary>
    private static List<TransformPart>? Grouped(TransformGroup group)
    {
        var parts = new List<TransformPart>();
        foreach (var child in group.Children.Reverse())
        {
            if ((Moved(child) ? Functions(child) : [new($"{CssValues.Matrix(child.Value)}")]) is not { } functions)
            {
                return null;
            }

            parts.AddRange(parts.Count == 0 ? functions : [new(" "), .. functions]);
        }

        return parts;
    }

    private static AvaloniaProperty[] Members(ITransform transform) => transform switch
    {
        RotateTransform => [RotateTransform.AngleProperty, RotateTransform.CenterXProperty, RotateTransform.CenterYProperty],
        ScaleTransform => [ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty],
        TranslateTransform => [TranslateTransform.XProperty, TranslateTransform.YProperty],
        SkewTransform => [SkewTransform.AngleXProperty, SkewTransform.AngleYProperty],
        MatrixTransform => [MatrixTransform.MatrixProperty],
        Rotate3DTransform => [Rotate3DTransform.AngleXProperty, Rotate3DTransform.AngleYProperty, Rotate3DTransform.AngleZProperty, Rotate3DTransform.CenterXProperty, Rotate3DTransform.CenterYProperty, Rotate3DTransform.CenterZProperty, Rotate3DTransform.DepthProperty],
        _ => [],
    };

    private static List<TransformPart>? Functions(ITransform transform) => transform switch
    {
        RotateTransform rotate when LocalBindings.IsBound(rotate, RotateTransform.CenterXProperty) || LocalBindings.IsBound(rotate, RotateTransform.CenterYProperty) => null,
        RotateTransform { CenterX: 0, CenterY: 0 } rotate => [new("rotate(", rotate, RotateTransform.AngleProperty, ValueFormat.CssNumber), new("deg)")],
        RotateTransform rotate =>
        [
            new($"translate({CssValues.Px(rotate.CenterX)},{CssValues.Px(rotate.CenterY)}) rotate(", rotate, RotateTransform.AngleProperty, ValueFormat.CssNumber),
            new($"deg) translate({CssValues.Px(-rotate.CenterX)},{CssValues.Px(-rotate.CenterY)})"),
        ],
        ScaleTransform scale => [new("scale(", scale, ScaleTransform.ScaleXProperty, ValueFormat.CssNumber), new(",", scale, ScaleTransform.ScaleYProperty, ValueFormat.CssNumber), new(")")],
        TranslateTransform translate => [new("translate(", translate, TranslateTransform.XProperty, ValueFormat.CssNumber), new("px,", translate, TranslateTransform.YProperty, ValueFormat.CssNumber), new("px)")],
        SkewTransform skew => [new("matrix(1,", skew, SkewTransform.AngleYProperty, ValueFormat.Tangent), new(",", skew, SkewTransform.AngleXProperty, ValueFormat.Tangent), new(",1,0,0)")],
        MatrixTransform matrix => [new(string.Empty, matrix, MatrixTransform.MatrixProperty, ValueFormat.Matrix)],
        Rotate3DTransform turn => Turned(turn),
        TransformGroup group => Grouped(group),
        _ => null,
    };

    /// <summary>
    /// A 3D rotation as Avalonia composes it, in CSS's order: the perspective of its depth, the move back from its center,
    /// its rotations about Z, Y and X (applied from X) and the move to its center; its depth and center are not bound.
    /// </summary>
    private static List<TransformPart>? Turned(Rotate3DTransform turn)
    {
        if (new[] { Rotate3DTransform.CenterXProperty, Rotate3DTransform.CenterYProperty, Rotate3DTransform.CenterZProperty, Rotate3DTransform.DepthProperty }.Any(property => LocalBindings.IsBound(turn, property)))
        {
            return null;
        }

        var centered = Math.Abs(turn.CenterX) + Math.Abs(turn.CenterY) + Math.Abs(turn.CenterZ) > double.Epsilon;
        var back = centered ? $"translate3d({CssValues.Px(turn.CenterX)},{CssValues.Px(turn.CenterY)},{CssValues.Px(turn.CenterZ)}) " : string.Empty;
        var forth = centered ? $" translate3d({CssValues.Px(-turn.CenterX)},{CssValues.Px(-turn.CenterY)},{CssValues.Px(-turn.CenterZ)})" : string.Empty;
        return
        [
            new((turn.Depth == 0 ? string.Empty : $"perspective({CssValues.Px(turn.Depth)}) ") + back + "rotateZ(", turn, Rotate3DTransform.AngleZProperty, ValueFormat.CssNumber),
            new("deg) rotateY(", turn, Rotate3DTransform.AngleYProperty, ValueFormat.CssNumber),
            new("deg) rotateX(", turn, Rotate3DTransform.AngleXProperty, ValueFormat.CssNumber),
            new("deg)" + forth),
        ];
    }
}

/// <summary>A piece of a bound transform: its text, then the value of a member when it names one.</summary>
internal readonly record struct TransformPart(string Before, AvaloniaObject? Target = null, AvaloniaProperty? Property = null, ValueFormat Format = ValueFormat.Text);

internal readonly record struct InlineSlot(string Name, AvaloniaProperty? Property, ValueFormat Format, string Suffix)
{
    /// <summary>The object whose property the slot writes, when it is not the control itself (a grid's row definition).</summary>
    public AvaloniaObject? Target { get; init; }

    /// <summary>What the slot's format needs besides the value: the variant of a bound image brush's bitmap (<see cref="Hosting.ImageVariant"/>).</summary>
    public string? Argument { get; init; }

    /// <summary>Whether a style's setter binds the value, not the control itself (a canvas item's place its container's style binds).</summary>
    public bool Styled { get; init; }
}

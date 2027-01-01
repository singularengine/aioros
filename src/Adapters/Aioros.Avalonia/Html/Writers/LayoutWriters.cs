using System.Globalization;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Vectors;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

internal static class LayoutWriters
{
    /// <summary>
    /// A separator as Fluent's template draws it (Avalonia 12.2.1 <c>Themes.Fluent/Controls/Separator.xaml</c>): a border of
    /// the separator's <c>Height</c>, aligned as the separator, whose padding is the separator's margin, so the separator
    /// is at least that margin wide again and draws its line only over that border, not its whole box: a line as wide as
    /// the margin where it is aligned rather than stretched, one pixel tall in the middle of a taller box, at the whole
    /// pixel Avalonia rounds its offset down to at the half (<c>Layoutable.ArrangeCore</c>). A theme with its own template
    /// fills the box.
    /// </summary>
    public static void WriteSeparator(HtmlContext context, Separator separator, ParentKind parent)
    {
        if (context.Plan.Planning && (Plans.LocalBindings.IsBound(separator, Layoutable.MarginProperty) || Plans.LocalBindings.IsBound(separator, Layoutable.HeightProperty)
            || Plans.LocalBindings.IsBound(separator, Layoutable.HorizontalAlignmentProperty) || Plans.LocalBindings.IsBound(separator, Layoutable.VerticalAlignmentProperty)))
        {
            context.Plan.Fail("Separator's line follows a bound margin, height or alignment");
        }

        var style = context.Box(separator, parent);
        style.Append(separator.Margin == default ? "margin:0;" : string.Empty);
        style.Append("border:0;flex-shrink:0;");
        style.Append(ThemeLooks.FromFluent(separator, typeof(Separator)) ? SeparatorLine(separator) : CssValues.Paint(separator.Background) is { } background ? $"background:{background};" : string.Empty);
        context.Plan.Literal("<hr");
        context.Root(separator, null, style);
        context.Plan.Literal(">");
    }

    private static string SeparatorLine(Separator separator)
    {
        var margin = separator.Margin;
        var padding = $"padding-inline:{CssValues.Px(margin.Left)} {CssValues.Px(margin.Right)};"
            + (double.IsNaN(separator.Height) ? $"padding-block:{CssValues.Px(margin.Top)} {CssValues.Px(margin.Bottom)};" : string.Empty);
        if (CssValues.Brush(separator.Background) is not { } color)
        {
            return padding;
        }

        var across = separator.HorizontalAlignment == HorizontalAlignment.Stretch ? "100%" : $"min(100%,{CssValues.Px(margin.Left + margin.Right)})";
        var down = !double.IsNaN(separator.Height) ? $"min(100%,{CssValues.Px(separator.Height)})"
            : separator.VerticalAlignment == VerticalAlignment.Stretch ? "100%" : $"min(100%,{CssValues.Px(margin.Top + margin.Bottom)})";
        const string Middle = "round(down,50%,1px)";
        var x = separator.HorizontalAlignment switch
        {
            HorizontalAlignment.Center => Middle,
            HorizontalAlignment.Right => "100%",
            _ => "0",
        };
        var y = separator.VerticalAlignment switch
        {
            VerticalAlignment.Top => "0",
            VerticalAlignment.Bottom => "100%",
            _ => Middle,
        };
        return padding + $"background:linear-gradient({color},{color}) {x} {y}/{across} {down} no-repeat;";
    }

    public static void WriteThemeScope(HtmlContext context, ThemeVariantScope scope, ParentKind parent)
    {
        var style = context.Box(scope, parent);
        style.Append(scope.ActualThemeVariant == ThemeVariant.Dark ? "color-scheme:dark;" : "color-scheme:light;");
        style.Append(CssValues.Brush(scope.GetValue(TextElement.ForegroundProperty)) is { } color ? $"color:{color};" : string.Empty);
        WriteDecorator(context, scope, style);
    }

    /// <summary>
    /// An acrylic border as Skia draws it in a window without transparency (<c>DrawingContextImpl.CreateAcrylicPaint</c>,
    /// read in Avalonia 12.2.1): the material's effective tint over its luminosity color, which shows what lies under the
    /// border through the material's opacity, since such a window compensates nothing (LAYOUT-18); Skia blurs nothing under it.
    /// </summary>
    public static void WriteAcrylic(HtmlContext context, ExperimentalAcrylicBorder acrylic, ParentKind parent)
    {
        var style = context.Box(acrylic, parent);
        if (acrylic.Material is IExperimentalAcrylicMaterial material)
        {
            var tint = CssValues.Color(material.TintColor);
            var luminosity = material.MaterialColor;
            var opacity = material is ExperimentalAcrylicMaterial own ? Math.Clamp(own.MaterialOpacity, 0, 1) : luminosity.A / 255.0;
            var backdrop = Color.FromArgb((byte)Math.Round(255 * opacity), luminosity.R, luminosity.G, luminosity.B);
            style.Append(CultureInfo.InvariantCulture, $"background:linear-gradient({tint},{tint}),{CssValues.Color(backdrop)};");
        }

        BoxStyles.Fill(style, null, null, default, acrylic.CornerRadius, acrylic.Padding, resetBorder: false);
        WriteDecorator(context, acrylic, style);
    }

    /// <summary>
    /// A layout transform as Avalonia's <c>LayoutTransformControl</c> lays it out: its box the bounds of the transformed
    /// child, and the child at its own size transformed about its corner (<c>RenderTransformOrigin</c> 0,0), moved by the
    /// corner of its transformed bounds as its arrange moves it; a scale the model gives is a
    /// slot of the child's transform and of the box's size, the child's own size scaled, around a child of a fixed size.
    /// </summary>
    public static void WriteLayoutTransform(HtmlContext context, LayoutTransformControl control, ParentKind parent)
    {
        if (control.Child is not { } child)
        {
            return;
        }

        if (LocalBindings.IsBound(control, LayoutTransformControl.LayoutTransformProperty))
        {
            WriteBound(context, control, child, parent);
            return;
        }

        var scaled = control.LayoutTransform is ScaleTransform scale && (LocalBindings.IsBound(scale, ScaleTransform.ScaleXProperty) || LocalBindings.IsBound(scale, ScaleTransform.ScaleYProperty)) ? scale : null;
        if (scaled is null && control.LayoutTransform is not { Value: { IsIdentity: false } })
        {
            WriteUntransformed(context, control, child, parent);
            return;
        }

        if (!control.IsMeasureValid)
        {
            control.Measure(Size.Infinity);
        }

        var inner = child.DesiredSize;
        var matrix = control.LayoutTransform!.Value;
        var style = Transformed(context, control, parent);
        if (scaled is not null)
        {
            WriteScaled(context, control, child, scaled, style);
            return;
        }

        if (ScaledTransforms.Scales(matrix))
        {
            ScaledTransforms.WriteConstant(context, control, child, style, matrix);
            return;
        }

        WarnWhenStretched(context, control);
        var bounds = new Rect(inner).TransformToAABB(matrix);
        var size = bounds.Size;
        var placed = matrix * Matrix.CreateTranslation(-bounds.X, -bounds.Y);
        style.Append(CultureInfo.InvariantCulture, $"width:{CssValues.Px(size.Width)};height:{CssValues.Px(size.Height)};");
        var mirrored = RightToLeft(control);
        var transform = new System.Text.StringBuilder($"width:{CssValues.Px(inner.Width)};height:{CssValues.Px(inner.Height)};transform-origin:{Corner(mirrored)};transform:{MirroredFlows.Transform(CssValues.Matrix(placed), mirrored)};");
        context.Plan.Literal($"<div class=\"{context.Classes(control, null, style)}\"><div class=\"{context.Sheet.Class(null, transform)}\">");
        context.Write(child, ParentKind.Single);
        context.Plan.Literal("</div></div>");
    }

    /// <summary>Reports a rotation or a skew in a slot it may not fill, whose arrange the browser cannot compute (LAYOUT-251).</summary>
    private static void WarnWhenStretched(HtmlContext context, LayoutTransformControl control)
    {
        if ((control.HorizontalAlignment == HorizontalAlignment.Stretch && double.IsNaN(control.Width)) || (control.VerticalAlignment == VerticalAlignment.Stretch && double.IsNaN(control.Height)))
        {
            context.Plan.Warn($"{(SourcePositions.Of(control, []) is { } at ? at + ": " : string.Empty)}a LayoutTransformControl that rotates or skews its child and stretches in its slot: where the slot is larger than the transformed child, Avalonia arranges the child in the largest rectangle the transform fits in the slot, which the browser cannot compute, so the web draws the child at the corner of its transformed bounds: size or align the control");
        }
    }

    /// <summary>
    /// A layout transform that transforms nothing: its child in its place, or, when the control has a size of its own or
    /// clips its child as it does by default (LAYOUT-248), the control's box around it.
    /// </summary>
    private static void WriteUntransformed(HtmlContext context, LayoutTransformControl control, Control child, ParentKind parent)
    {
        if (!Clipping.Clips(control) && double.IsNaN(control.Width) && double.IsNaN(control.Height))
        {
            context.Write(child, parent);
            return;
        }

        context.Plan.Literal($"<div class=\"{context.Classes(control, "c", context.Box(control, parent))}\">");
        context.Write(child, ParentKind.Single);
        context.Plan.Literal("</div>");
    }

    /// <summary>
    /// A whole layout transform the model gives (through a converter, as Kinship's zoom), around a child of a fixed size:
    /// the box's size and the child's placed matrix are slots of the transform, each computed from the child's size as
    /// <see cref="WriteLayoutTransform"/> computes them for a constant transform.
    /// </summary>
    private static void WriteBound(HtmlContext context, LayoutTransformControl control, Control child, ParentKind parent)
    {
        if (double.IsNaN(child.Width) || double.IsNaN(child.Height))
        {
            context.Plan.Fail("LayoutTransformControl's LayoutTransform is bound around a child without a fixed Width and Height, whose laid out size the plan cannot compute");
        }

        if (!control.IsMeasureValid)
        {
            control.Measure(Size.Infinity);
        }

        var inner = child.DesiredSize;
        var mirrored = RightToLeft(control);
        var size = string.Create(CultureInfo.InvariantCulture, $"{inner.Width},{inner.Height}") + (mirrored ? ",mirrored" : string.Empty);
        var style = Transformed(context, control, parent);
        var transform = new System.Text.StringBuilder($"width:{CssValues.Px(inner.Width)};height:{CssValues.Px(inner.Height)};transform-origin:{Corner(mirrored)};");
        context.Plan.Literal($"<div class=\"{context.Classes(control, null, style)}\" style=\"");
        context.Plan.Value(control, LayoutTransformControl.LayoutTransformProperty, ValueFormat.LayoutBox, size);
        context.Plan.Literal($"\"><div class=\"{context.Sheet.Class(null, transform)}\" style=\"");
        context.Plan.Value(control, LayoutTransformControl.LayoutTransformProperty, ValueFormat.LayoutPlacement, size);
        context.Plan.Literal("\">");
        context.Write(child, ParentKind.Single);
        context.Plan.Literal("</div></div>");
    }

    /// <summary>
    /// The box of a layout transform, which carries its transformed size: Avalonia's <c>LayoutTransformControl</c> wants the
    /// bounds of its transformed child and is never arranged smaller, so an only child stretched in its parent grows from
    /// that size into its slot rather than from none, which would size it by its child's untransformed box.
    /// </summary>
    private static System.Text.StringBuilder Transformed(HtmlContext context, LayoutTransformControl control, ParentKind parent) =>
        context.Box(control, parent, size: false).Replace(BoxStyles.Fills, BoxStyles.Grows);

    /// <summary>The box of a child of this size (<c>width,height</c>) under a bound layout transform: the bounds of its transformed rectangle.</summary>
    public static ValueFormatter Box(string? size) => value =>
    {
        var (bounds, _) = Bounds(size, value);
        return $"width:{CssValues.Px(bounds.Width)};height:{CssValues.Px(bounds.Height)}";
    };

    /// <summary>The child's matrix under a bound layout transform, moved by the corner of its transformed bounds as Avalonia's arrange moves it, mirrored in a control that flows right to left.</summary>
    public static ValueFormatter Placement(string? size) => value =>
    {
        var (bounds, matrix) = Bounds(size, value);
        return $"transform:{MirroredFlows.Transform(CssValues.Matrix(matrix * Matrix.CreateTranslation(-bounds.X, -bounds.Y)), size?.EndsWith(",mirrored", StringComparison.Ordinal) == true)}";
    };

    /// <summary>
    /// Whether a layout transform control flows right to left: its child, transformed about its top left corner in the
    /// control's space, is drawn through the control's mirror (<see cref="MirroredFlows"/>), so the web transforms it
    /// about its top right corner, conjugated by the mirror.
    /// </summary>
    public static bool RightToLeft(LayoutTransformControl control) => control.FlowDirection == global::Avalonia.Media.FlowDirection.RightToLeft;

    /// <summary>The corner a layout transform's child is transformed about: its top left, its top right where it is mirrored.</summary>
    public static string Corner(bool mirrored) => mirrored ? "100% 0" : "0 0";

    private static (Rect Bounds, Matrix Matrix) Bounds(string? size, object? value)
    {
        var parts = (size ?? "0,0").Split(',');
        var inner = new Size(double.Parse(parts[0], CultureInfo.InvariantCulture), double.Parse(parts[1], CultureInfo.InvariantCulture));
        var matrix = value is ITransform transform ? transform.Value : Matrix.Identity;
        return (new Rect(inner).TransformToAABB(matrix), matrix);
    }

    private static void WriteScaled(HtmlContext context, LayoutTransformControl control, Control child, ScaleTransform scale, System.Text.StringBuilder style)
    {
        if (double.IsNaN(child.Width) || double.IsNaN(child.Height) || scale.ScaleX < 0 || scale.ScaleY < 0)
        {
            context.Plan.Fail("LayoutTransformControl's ScaleTransform is bound around a child without a fixed Width and Height, or with a negative scale, whose laid out size the plan cannot compute");
        }

        ScaledTransforms.WriteBound(context, control, child, scale, style);
    }

    public static void WriteDrawing(HtmlContext context, Control control, ParentKind parent)
    {
        var style = context.Box(control, parent, size: false);
        style.Append("flex-shrink:0;");
        var follows = DrawnWidths.Follows(control);
        style.Append(follows ? "width:100%;height:auto;" : double.IsNaN(control.Width) && control.HorizontalAlignment == HorizontalAlignment.Stretch ? "max-width:100%;height:auto;" : string.Empty);
        var name = global::Avalonia.Automation.AutomationProperties.GetName(control);
        var label = string.IsNullOrEmpty(name) ? " aria-hidden=\"true\"" : $" role=\"img\" aria-label=\"{CssValues.Encode(name)}\"";
        var classes = context.Classes(control, null, style);
        if (DrawnFrames.Eased(control).ToList() is { Count: > 0 } eased)
        {
            context.Plan.Warn($"{control.GetType().Name} eases {string.Join(", ", eased)} in its Render, which the browser cannot run, so a new value is drawn at once on the web");
        }

        try
        {
            if (DrawnFrames.Write(context, control, label, classes) is { } frames)
            {
                Drawn(context, control, frames, follows);
                return;
            }

            if (Drawings.Svg(control, $"{label} class=\"{classes}\"") is { } svg)
            {
                Drawn(context, control, svg, follows);
                return;
            }

            var png = Drawings.Render(control);
            context.Plan.Literal($"<img src=\"data:image/png;base64,{png.Base64}\" alt=\"{CssValues.Encode(name)}\" width=\"{png.Width}\" height=\"{png.Height}\" class=\"{classes}\">");
        }
        catch (Exception error) when (error is not (OutOfMemoryException or PlanMissException))
        {
            var size = control.Bounds.Size;
            context.Plan.Warn($"{control.GetType().Name}.Render threw {error.GetType().Name} ({error.Message}), so the web draws it empty at its size, and the rest of the page is written");
            context.Plan.Literal($"<svg width=\"{CssValues.Num(size.Width)}\" height=\"{CssValues.Num(size.Height)}\" viewBox=\"0 0 {CssValues.Num(size.Width)} {CssValues.Num(size.Height)}\"{label} class=\"{classes}\"></svg>");
        }
    }

    /// <summary>A drawing, marked where it follows the page's width with the event the browser posts that width in (<see cref="DrawnWidths"/>).</summary>
    private static void Drawn(HtmlContext context, Control control, string html, bool follows)
    {
        var open = html.IndexOf('>', StringComparison.Ordinal);
        if (!follows || open < 0)
        {
            context.Plan.Literal(html);
            return;
        }

        context.Plan.Literal(html[..open]);
        Events.HandledEvents.Write(context, control);
        context.Plan.Literal(html[open..]);
    }

    private static void WriteDecorator(HtmlContext context, Decorator decorator, System.Text.StringBuilder style)
    {
        context.Plan.Literal("<div");
        context.Root(decorator, "c", style);
        context.Plan.Literal(">");
        if (decorator.Child is { } child)
        {
            context.Write(child, ParentKind.Single);
        }

        context.Plan.Literal("</div>");
    }
}

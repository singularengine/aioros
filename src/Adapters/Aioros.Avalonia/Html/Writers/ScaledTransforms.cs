using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A layout transform that scales its child, placed as <c>LayoutTransformControl.ArrangeOverride</c> places it in its
/// slot (LAYOUT-251): the child is arranged in the slot divided by the scale, by its own alignment and margin, and its
/// render transform scales it about its own corner, so the margin and the alignment's offset stay unscaled. The control's
/// box is at least the scaled child; inside it, an absolute room of the slot's size over the scale lays out a holder of
/// the child's unscaled size and margin, and the child's transformed box starts at the holder's corner. In a control that
/// flows right to left, whose space Avalonia mirrors, the room, the holder's margin and the scale's corner are at the right.
/// </summary>
internal static class ScaledTransforms
{
    /// <summary>Whether a constant transform only scales, up on both axes or down, about the origin.</summary>
    public static bool Scales(Matrix matrix) =>
        matrix is { M12: 0, M21: 0, M31: 0, M32: 0, M11: > 0, M22: > 0 };

    public static void WriteConstant(HtmlContext context, LayoutTransformControl control, Control child, StringBuilder style, Matrix matrix)
    {
        var (x, y) = (CssValues.Num(matrix.M11), CssValues.Num(matrix.M22));
        var inner = child.DesiredSize;
        style.Append("position:relative;").Append(Least(control, inner.Width * matrix.M11, horizontal: true)).Append(Least(control, inner.Height * matrix.M22, horizontal: false));
        var mirrored = LayoutWriters.RightToLeft(control);
        var room = new StringBuilder(Room(child, mirrored)).Append(CultureInfo.InvariantCulture, $"width:calc(100% / {x});height:calc(100% / {y});");
        var scaled = new StringBuilder(Scaled(child, mirrored)).Append(Offsets(child, x, y, mirrored)).Append(CultureInfo.InvariantCulture, $"transform:scale({x},{y});");
        context.Plan.Literal($"<div class=\"{context.Classes(control, null, style)}\"><div class=\"{context.Sheet.Class(null, room)}\"><div class=\"{context.Sheet.Class(null, new StringBuilder(Holder(child, mirrored)))}\"><div class=\"{context.Sheet.Class("c", scaled)}\">");
        context.Write(child, ParentKind.Single);
        context.Plan.Literal("</div></div></div></div>");
    }

    /// <summary>
    /// The control's size on an axis: its own <c>Width</c> or <c>Height</c>, which Avalonia's <c>MeasureCore</c> takes over the
    /// scaled child; else at least the scaled child within its limits, the minimum winning over the maximum, and, where the
    /// control is measured with bounded room across, no wider than its slot, since <c>LayoutTransformControl</c> measures its
    /// child in the room the transform leaves and wants no more than that (<c>LayoutTransformControl.MeasureOverride</c>).
    /// </summary>
    private static string Least(LayoutTransformControl control, double scaled, bool horizontal)
    {
        var (name, own, property, least, most) = horizontal
            ? ("width", control.Width, Layoutable.WidthProperty, control.MinWidth, control.MaxWidth)
            : ("height", control.Height, Layoutable.HeightProperty, control.MinHeight, control.MaxHeight);
        if (!double.IsNaN(own) && !LocalBindings.IsBound(control, property))
        {
            return $"{name}:{CssValues.Px(own)};";
        }

        var held = CssValues.Px(Math.Max(Math.Min(scaled, most), least));
        return horizontal && Measured(control) is { } room
            ? $"min-width:max({CssValues.Px(least)},min({held},{room}));"
            : $"min-{name}:{held};";
    }

    /// <summary>
    /// The room the control is measured in across: the length of the ancestor that bounds it, less the control's margin, or
    /// its slot where the room comes from the window; none where it is measured without bounds.
    /// </summary>
    private static string? Measured(LayoutTransformControl control)
    {
        if (MeasureRoom.Unbounded(control, horizontal: true))
        {
            return null;
        }

        var bound = MeasureRoom.Bound(control, horizontal: true);
        if (double.IsFinite(bound))
        {
            return CssValues.Px(Math.Max(0, bound - control.Margin.Left - control.Margin.Right));
        }

        return BoxStyles.Slot(control);
    }

    /// <summary>The same around a scale the model gives, each size, offset and the transform a slot of the scale.</summary>
    public static void WriteBound(HtmlContext context, LayoutTransformControl control, Control child, ScaleTransform scale, StringBuilder style)
    {
        var inner = child.DesiredSize;
        var mirrored = LayoutWriters.RightToLeft(control);
        style.Append("position:relative;");
        context.Plan.Literal($"<div class=\"{context.Classes(control, null, style)}\" style=\"min-width:calc({CssValues.Px(inner.Width)}*");
        X(context, scale);
        context.Plan.Literal($");min-height:calc({CssValues.Px(inner.Height)}*");
        Y(context, scale);
        context.Plan.Literal($")\"><div class=\"{context.Sheet.Class(null, new StringBuilder(Room(child, mirrored)))}\" style=\"width:calc(100% / ");
        X(context, scale);
        context.Plan.Literal(");height:calc(100% / ");
        Y(context, scale);
        context.Plan.Literal($")\"><div class=\"{context.Sheet.Class(null, new StringBuilder(Holder(child, mirrored)))}\"><div class=\"{context.Sheet.Class("c", new StringBuilder(Scaled(child, mirrored)))}\" style=\"margin-{MirroredFlows.Side("left", mirrored)}:calc({CssValues.Px(-child.Margin.Left)}*");
        X(context, scale);
        context.Plan.Literal($");margin-top:calc({CssValues.Px(-child.Margin.Top)}*");
        Y(context, scale);
        context.Plan.Literal(");transform:scale(");
        X(context, scale);
        context.Plan.Literal(",");
        Y(context, scale);
        context.Plan.Literal(")\">");
        context.Write(child, ParentKind.Single);
        context.Plan.Literal("</div></div></div></div>");
    }

    private static void X(HtmlContext context, ScaleTransform scale) => context.Plan.Value(scale, ScaleTransform.ScaleXProperty, ValueFormat.CssNumber);

    private static void Y(HtmlContext context, ScaleTransform scale) => context.Plan.Value(scale, ScaleTransform.ScaleYProperty, ValueFormat.CssNumber);

    private static string Room(Control child, bool mirrored) =>
        $"position:absolute;{MirroredFlows.Side("left", mirrored)}:0;top:0;display:flex;justify-content:{Side(child.HorizontalAlignment switch { HorizontalAlignment.Left => -1, HorizontalAlignment.Right => 1, _ => 0 })};align-items:{Side(child.VerticalAlignment switch { VerticalAlignment.Top => -1, VerticalAlignment.Bottom => 1, _ => 0 })};";

    private static string Side(int side) => side switch { < 0 => "flex-start", > 0 => "flex-end", _ => "center" };

    /// <summary>The child's place in the room: its unscaled size, or the room's on an axis it stretches on, and its margin.</summary>
    private static string Holder(Control child, bool mirrored)
    {
        var margin = child.Margin;
        var size = child.DesiredSize;
        var across = Stretches(child, horizontal: true) ? "flex:1 1 0%;min-width:0;" : $"flex:none;width:{CssValues.Px(size.Width - margin.Left - margin.Right)};";
        var down = Stretches(child, horizontal: false) ? "align-self:stretch;" : $"height:{CssValues.Px(size.Height - margin.Top - margin.Bottom)};";
        var (right, left) = mirrored ? (margin.Left, margin.Right) : (margin.Right, margin.Left);
        return $"{across}{down}margin:{CssValues.Px(margin.Top)} {CssValues.Px(right)} {CssValues.Px(margin.Bottom)} {CssValues.Px(left)};";
    }

    /// <summary>The scaled box, the holder grown by the child's own margin, which the child writes inside it and the scale scales.</summary>
    private static string Scaled(Control child, bool mirrored)
    {
        var margin = child.Margin;
        return string.Create(CultureInfo.InvariantCulture, $"width:calc(100% + {CssValues.Px(margin.Left + margin.Right)});height:calc(100% + {CssValues.Px(margin.Top + margin.Bottom)});transform-origin:{LayoutWriters.Corner(mirrored)};");
    }

    private static string Offsets(Control child, string x, string y, bool mirrored) =>
        $"margin-{MirroredFlows.Side("left", mirrored)}:calc({CssValues.Px(-child.Margin.Left)} * {x});margin-top:calc({CssValues.Px(-child.Margin.Top)} * {y});";

    private static bool Stretches(Control child, bool horizontal) =>
        horizontal
            ? child.HorizontalAlignment == HorizontalAlignment.Stretch && double.IsNaN(child.Width)
            : child.VerticalAlignment == VerticalAlignment.Stretch && double.IsNaN(child.Height);
}

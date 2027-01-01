using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

internal static class RelativePlacement
{
    private static readonly AvaloniaProperty[] References =
    [
        RelativePanel.AboveProperty, RelativePanel.BelowProperty, RelativePanel.LeftOfProperty, RelativePanel.RightOfProperty,
        RelativePanel.AlignLeftWithProperty, RelativePanel.AlignRightWithProperty, RelativePanel.AlignTopWithProperty, RelativePanel.AlignBottomWithProperty,
        RelativePanel.AlignHorizontalCenterWithProperty, RelativePanel.AlignVerticalCenterWithProperty,
    ];

    /// <summary>
    /// A relative panel's own box: the place its children are positioned in, clipped to its bounds unless it says
    /// otherwise, as Avalonia's <c>RelativePanel</c> clips by default (LAYOUT-215); a panel without a height of its own as
    /// tall as Avalonia measures its children, and one without a width that does not stretch across, or is given an unbounded
    /// width, as wide as they are (<c>RelativePanel.MeasureOverride</c> desires its children's bounds on an axis where it has
    /// no size and does not stretch, LAYOUT-246); a panel that stretches across a bounded room desires all of it
    /// (<c>RelativePanelGraph.GetBoundingSize</c>), so it is as wide as its parent's room even where the parent is sized by
    /// its content, an infinite width held by <c>max-width:stretch</c> (LAYOUT-287).
    /// </summary>
    public static void Layout(RelativePanel panel, StringBuilder style)
    {
        style.Append("position:relative;anchor-scope:all;");
        if (!double.IsNaN(panel.Height) && !double.IsNaN(panel.Width))
        {
            return;
        }

        panel.Measure(new Size(double.IsNaN(panel.Width) ? double.PositiveInfinity : panel.Width, double.IsNaN(panel.Height) ? double.PositiveInfinity : panel.Height));
        if (double.IsNaN(panel.Height))
        {
            style.Append(CultureInfo.InvariantCulture, $"min-height:{CssValues.Px(panel.DesiredSize.Height - panel.Margin.Top - panel.Margin.Bottom)};");
        }

        if (double.IsNaN(panel.Width) && (panel.HorizontalAlignment != HorizontalAlignment.Stretch || Writers.MeasureRoom.Unbounded(panel, horizontal: true)))
        {
            style.Append(CultureInfo.InvariantCulture, $"min-width:{CssValues.Px(panel.DesiredSize.Width - panel.Margin.Left - panel.Margin.Right)};");
        }
        else if (double.IsNaN(panel.Width) && !LocalBindings.IsBound(panel, Layoutable.WidthProperty))
        {
            style.Append(double.IsPositiveInfinity(panel.MaxWidth) && !LocalBindings.IsBound(panel, Layoutable.MaxWidthProperty) ? "width:calc(infinity * 1px);max-width:stretch;" : "width:calc(infinity * 1px);");
        }

        style.Append(Filled(panel));
    }

    /// <summary>
    /// The height of a stretched panel in a wrap panel's line: the whole room the wrap panel measures it in, as Avalonia's
    /// <c>RelativePanel.MeasureOverride</c> desires its room on an axis where it stretches and has no length, and the line
    /// is as tall as its tallest item (LAYOUT-287); a stack, a grid row or a dock already stretches it there.
    /// </summary>
    private static string Filled(RelativePanel panel)
    {
        if (!double.IsNaN(panel.Height) || panel.VerticalAlignment != VerticalAlignment.Stretch || panel.GetVisualParent() is not WrapPanel
            || LocalBindings.IsBound(panel, Layoutable.HeightProperty) || Writers.MeasureRoom.Unbounded(panel, horizontal: false))
        {
            return string.Empty;
        }

        var sides = panel.Margin.Top + panel.Margin.Bottom;
        return sides == 0 ? "height:100%;" : $"height:calc(100% - {CssValues.Px(sides)});";
    }

    public static string Of(Control child)
    {
        if (child.GetVisualParent() is not RelativePanel panel)
        {
            return string.Empty;
        }

        var style = new StringBuilder("position:absolute;");
        if (panel.Children.Any(sibling => References.Any(property => ReferenceEquals(sibling.GetValue(property), child))))
        {
            style.Append(CultureInfo.InvariantCulture, $"anchor-name:{Anchor(panel, child)};");
        }

        Horizontal(panel, child, style);
        Vertical(panel, child, style);
        return style.Append(Layer(panel, child)).ToString();
    }

    /// <summary>
    /// The largest width of a child, the room Avalonia's <c>RelativePanel</c> measures it with: the panel's width less the
    /// offsets its left and right edges have before it is measured, from the panel's edges, an aligned edge or a sibling
    /// it is right of (<c>RelativePanel.cs:300-386</c>), which the box's inset-modified containing block gives
    /// (<c>stretch</c>). A sibling it is left of or centered with sets no offset before the measure (<c>:389-392</c>), so
    /// such a child has the panel's whole width less its margins, and no limit where its left edge is placed as well.
    /// </summary>
    public static string? Room(Control child)
    {
        if (child.GetVisualParent() is not RelativePanel panel)
        {
            return "stretch";
        }

        var left = RelativePanel.GetAlignLeftWithPanel(child) || Target(panel, child, RelativePanel.AlignLeftWithProperty) is not null || Target(panel, child, RelativePanel.RightOfProperty) is not null;
        var right = RelativePanel.GetAlignRightWithPanel(child) || Target(panel, child, RelativePanel.AlignRightWithProperty) is not null;
        var leftOf = !right && Target(panel, child, RelativePanel.LeftOfProperty) is not null;
        var centered = !left && !right && Target(panel, child, RelativePanel.AlignHorizontalCenterWithProperty) is not null;
        return leftOf && left ? null : leftOf || centered ? BoxStyles.Slot(child) : "stretch";
    }

    private static void Horizontal(RelativePanel panel, Control child, StringBuilder style)
    {
        if (Gains(panel, vertical: false))
        {
            style.Append(Placed(panel, child, vertical: false));
            return;
        }

        var mirrored = MirroredFlows.Mirrored(child);
        var left = MirroredFlows.Side("left", mirrored);
        var start = Edge(panel, child, RelativePanel.GetAlignLeftWithPanel(child), $"{left}:0;", mirrored, ("left", RelativePanel.AlignLeftWithProperty, "left"), ("left", RelativePanel.RightOfProperty, "right"));
        var end = Edge(panel, child, RelativePanel.GetAlignRightWithPanel(child), $"{MirroredFlows.Side("right", mirrored)}:0;", mirrored, ("right", RelativePanel.AlignRightWithProperty, "right"), ("right", RelativePanel.LeftOfProperty, "left"));
        var center = RelativePanel.GetAlignHorizontalCenterWithPanel(child);
        var centerWith = Target(panel, child, RelativePanel.AlignHorizontalCenterWithProperty);
        style.Append(start).Append(end);
        if (center)
        {
            style.Append(double.IsNaN(child.Width) ? "left:0;right:0;margin-inline:auto;width:fit-content;" : "left:0;right:0;margin-inline:auto;");
        }
        else if (centerWith is not null)
        {
            style.Append(CultureInfo.InvariantCulture, $"position-anchor:{centerWith};justify-self:anchor-center;");
        }
        else if (start.Length == 0 && end.Length == 0)
        {
            style.Append(CultureInfo.InvariantCulture, $"{left}:0;");
        }
    }

    private static void Vertical(RelativePanel panel, Control child, StringBuilder style)
    {
        if (Gains(panel, vertical: true))
        {
            style.Append(Placed(panel, child, vertical: true));
            return;
        }

        var start = Edge(panel, child, RelativePanel.GetAlignTopWithPanel(child), "top:0;", false, ("top", RelativePanel.AlignTopWithProperty, "top"), ("top", RelativePanel.BelowProperty, "bottom"));
        var end = Edge(panel, child, RelativePanel.GetAlignBottomWithPanel(child), "bottom:0;", false, ("bottom", RelativePanel.AlignBottomWithProperty, "bottom"), ("bottom", RelativePanel.AboveProperty, "top"));
        var center = RelativePanel.GetAlignVerticalCenterWithPanel(child);
        var centerWith = Target(panel, child, RelativePanel.AlignVerticalCenterWithProperty);
        style.Append(start).Append(end);
        if (center)
        {
            style.Append(double.IsNaN(child.Height) ? "top:0;bottom:0;margin-block:auto;height:fit-content;" : "top:0;bottom:0;margin-block:auto;");
        }
        else if (centerWith is not null)
        {
            style.Append(CultureInfo.InvariantCulture, $"position-anchor:{centerWith};align-self:anchor-center;");
        }
        else if (start.Length == 0 && end.Length == 0)
        {
            style.Append("top:0;");
        }
    }

    /// <summary>
    /// A child's place on an axis where the panel can be laid out larger than its children's bounds: Avalonia's
    /// <c>RelativePanel</c> arranges each child in the rectangle from the near offset to the far offset it found when it
    /// measured the children within their bounds (<c>RelativePanel.cs:123</c>), so the rectangle grows by the room the panel
    /// gains past its measure and the child is aligned in it, a stretched child filling it and one with a length of its own
    /// centered, where anchored boxes keep their size and follow their siblings' grown edges (LAYOUT-293). The offsets are
    /// read by arranging the panel at its desired size, where each rectangle is the child's margin box.
    /// </summary>
    private static string Placed(RelativePanel panel, Control child, bool vertical)
    {
        var (property, own, limit, alignment) = vertical
            ? ("align-self", child.Height, child.MaxHeight, (int)child.VerticalAlignment)
            : ("justify-self", child.Width, child.MaxWidth, (int)child.HorizontalAlignment);
        var align = alignment switch
        {
            0 when double.IsNaN(own) && double.IsInfinity(limit) => string.Empty,
            0 or 2 => $"{property}:center;",
            1 => $"{property}:start;",
            _ => $"{property}:end;",
        };
        return Offset(panel, child, vertical, near: true) + Offset(panel, child, vertical, near: false) + align;
    }

    /// <summary>
    /// Whether the panel can be laid out larger than it measures its children on an axis: where it has no length of its
    /// own and a minimum, or where it stretches across a scroll viewer that measures it with unbounded room and arranges it
    /// at least as large as its viewport (<c>ScrollContentPresenter.ArrangeOverride</c>).
    /// </summary>
    private static bool Gains(RelativePanel panel, bool vertical)
    {
        var (length, minimum, stretched, property) = vertical
            ? (panel.Height, panel.MinHeight, panel.VerticalAlignment == VerticalAlignment.Stretch, Layoutable.HeightProperty)
            : (panel.Width, panel.MinWidth, panel.HorizontalAlignment == HorizontalAlignment.Stretch, Layoutable.WidthProperty);
        var scrolled = panel.GetVisualParent() is ScrollContentPresenter presenter && (vertical ? presenter.CanVerticallyScroll : presenter.CanHorizontallyScroll);
        return double.IsNaN(length) && !LocalBindings.IsBound(panel, property)
            && ((minimum > 0 && (!stretched || Writers.MeasureRoom.Unbounded(panel, !vertical))) || (stretched && scrolled))
            && Steady(panel);
    }

    private static readonly AvaloniaProperty[] Sizing =
    [
        Layoutable.WidthProperty, Layoutable.HeightProperty, Layoutable.MinWidthProperty, Layoutable.MinHeightProperty, Layoutable.MaxWidthProperty,
        Layoutable.MaxHeightProperty, Layoutable.MarginProperty, TextBlock.TextProperty, ContentControl.ContentProperty, TextBlock.FontSizeProperty,
        Decorator.PaddingProperty, TemplatedControl.PaddingProperty, Visual.IsVisibleProperty,
    ];

    /// <summary>
    /// Whether the offsets are the page's own: no length or text of a control inside the panel follows the model, as the
    /// offsets come from the children's measure alone; the panel's own lengths only decide the room it gains.
    /// </summary>
    private static bool Steady(RelativePanel panel) =>
        !panel.GetVisualDescendants().OfType<AvaloniaObject>().Any(element => Array.Exists(Sizing, property => LocalBindings.Follows(element, property)));

    /// <summary>A child's offset from the panel's near or far edge on an axis, read by arranging the panel at its desired size.</summary>
    private static string Offset(RelativePanel panel, Control child, bool vertical, bool near)
    {
        var size = new Size(Math.Max(0, panel.DesiredSize.Width - panel.Margin.Left - panel.Margin.Right), Math.Max(0, panel.DesiredSize.Height - panel.Margin.Top - panel.Margin.Bottom));
        panel.Arrange(new Rect(size));
        var (side, offset) = (vertical, near) switch
        {
            (true, true) => ("top", child.Bounds.Top - child.Margin.Top),
            (true, false) => ("bottom", size.Height - child.Bounds.Bottom - child.Margin.Bottom),
            (false, true) => ("left", child.Bounds.Left - child.Margin.Left),
            _ => ("right", size.Width - child.Bounds.Right - child.Margin.Right),
        };
        return string.Create(CultureInfo.InvariantCulture, $"{MirroredFlows.Side(side, MirroredFlows.Mirrored(child))}:{CssValues.Px(Math.Max(0, offset))};");
    }

    /// <summary>
    /// A child's edge on an axis, against the panel or a sibling's edge, its inset and the anchor's side swapped where the
    /// panel's space is mirrored (<see cref="MirroredFlows"/>); the margins it reaches past stay on Avalonia's sides.
    /// </summary>
    private static string Edge(RelativePanel panel, Control child, bool withPanel, string panelEdge, bool mirrored, params (string Inset, AvaloniaProperty Property, string Side)[] siblings)
    {
        if (withPanel)
        {
            return panelEdge;
        }

        foreach (var (inset, property, side) in siblings)
        {
            if (Target(panel, child, property) is { } anchor && child.GetValue(property) is Control target)
            {
                var margin = Beyond(target.Margin, side, aligned: side == inset);
                var (placed, against) = (MirroredFlows.Side(inset, mirrored), MirroredFlows.Side(side, mirrored));
                return margin == 0
                    ? $"{placed}:anchor({anchor} {against});"
                    : string.Create(CultureInfo.InvariantCulture, $"{placed}:calc(anchor({anchor} {against}) {(margin < 0 ? '+' : '-')} {CssValues.Px(Math.Abs(margin))});");
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// How far past an anchor's border edge the sibling's margin box reaches, which Avalonia's <c>RelativePanel</c> places
    /// children against (it arranges each in a rectangle of its desired size, margin included), where CSS anchors to the
    /// border box: positive where an aligned edge moves outward, negative where a neighbor's inset grows.
    /// </summary>
    private static double Beyond(Thickness margin, string side, bool aligned)
    {
        var reach = side switch
        {
            "left" => margin.Left,
            "right" => margin.Right,
            "top" => margin.Top,
            _ => margin.Bottom,
        };
        return aligned ? reach : -reach;
    }

    /// <summary>
    /// The children in an order where each comes after the siblings it is placed against, as Avalonia's <c>RelativePanel</c>
    /// sorts its dependency graph before arranging: CSS anchors a positioned box only to an anchor laid out before it
    /// (CSS Anchor Positioning, acceptable anchor elements); a cycle keeps the rest in their order.
    /// </summary>
    public static List<Control> Ordered(RelativePanel panel)
    {
        var left = panel.Children.ToList();
        var placed = new List<Control>(left.Count);
        while (left.Count > 0)
        {
            var next = left.Find(child => References.All(property => child.GetValue(property) is not Control target || ReferenceEquals(target, child) || !left.Contains(target)));
            if (next is null)
            {
                placed.AddRange(left);
                break;
            }

            placed.Add(next);
            left.Remove(next);
        }

        return placed;
    }

    /// <summary>A child's layer where the panel writes its children in another order than its own: its index, as Avalonia draws children in their order.</summary>
    private static string Layer(RelativePanel panel, Control child) =>
        child.ZIndex == 0 && !Ordered(panel).SequenceEqual(panel.Children)
            ? string.Create(CultureInfo.InvariantCulture, $"z-index:{panel.Children.IndexOf(child)};")
            : string.Empty;

    private static string? Target(RelativePanel panel, Control child, AvaloniaProperty property) =>
        child.GetValue(property) is Control target && panel.Children.Contains(target) ? Anchor(panel, target) : null;

    private static string Anchor(RelativePanel panel, Control target) =>
        string.IsNullOrEmpty(target.Name) ? "--a" + panel.Children.IndexOf(target).ToString(CultureInfo.InvariantCulture) : "--" + target.Name;
}

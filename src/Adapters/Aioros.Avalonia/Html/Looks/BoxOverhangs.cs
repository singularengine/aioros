using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Panels;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>Where a stretched control larger than its slot sits, as Avalonia's arrange places it.</summary>
internal static class BoxOverhangs
{
    private static readonly (string Mark, string Name, string Place)[] Hangs =
    [
        ("--aioros-overhang:center;", "ohc", "center"),
        ("--aioros-overhang:end;", "ohe", "flex-end"),
        ("--aioros-overhang:safe-end;", "ohs", "safe flex-end"),
    ];

    /// <summary>
    /// The mark of an only child aligned at its column's bottom whose margin is bound, so its inline margin overrides the
    /// <c>margin-top:auto</c> that would place it: its parent ends its margin box instead, at its top when it is taller in
    /// a scroll viewer, whose extent grows to hold it (LAYOUT-310).
    /// </summary>
    public static string Bottom(bool scrolled) => scrolled ? Hangs[2].Mark : Hangs[1].Mark;

    /// <summary>
    /// The mark of an only child that may be taller than its parent's room, which <see cref="Aligned"/> turns into the
    /// class whose rule aligns its overhang: Avalonia's <c>Layoutable.ArrangeCore</c> applies a control's <c>Height</c>
    /// and <c>MinHeight</c> after taking its slot, so they can make it taller than the slot, and then centers it there
    /// when it is stretched or centered, or ends it at the slot's bottom when it is aligned there (LAYOUT-279,
    /// LAYOUT-280). Without a length or a minimum of its own it is never taller than its slot, since
    /// <c>Layoutable.MeasureCore</c> clamps its desired size to the room (LAYOUT-281); a scroll viewer's content and a
    /// viewbox's child are arranged at their desired size and never overhang (<see cref="Unhung"/>).
    /// </summary>
    public static string Down(Control control, VerticalAlignment placed, bool scrolled) =>
        scrolled || placed == VerticalAlignment.Top || !OwnHeight(control) || Unhung(control)
            ? string.Empty
            : placed == VerticalAlignment.Bottom ? Hangs[1].Mark : Hangs[0].Mark;

    /// <summary>
    /// Takes an overhang's mark out of a box and gives its class, whose rule has the parent align the child's margin box
    /// with <c>justify-content</c>: a flex container gives its auto margins nothing when its free space is negative and
    /// aligns that space by <c>justify-content</c> instead (CSS Flexible Box Layout 1, §8.1), so the rule moves only a
    /// child taller than the room, which auto margins or its growth leave in place otherwise. The parent is the nearest one
    /// with a box, past the wrappers that have none (<see cref="Opacities.Wrappers"/>); nothing for a box without the mark.
    /// </summary>
    public static string? Aligned(StringBuilder style, StyleSheet sheet)
    {
        foreach (var (mark, name, place) in Hangs)
        {
            var at = style.ToString().IndexOf(mark, StringComparison.Ordinal);
            if (at >= 0)
            {
                style.Remove(at, mark.Length);
                sheet.AddRule(name, $":has(>.{name},>{Opacities.Wrappers}>.{name}){{justify-content:{place}}}\n");
                return name;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether the control cannot overhang its parent: a page's root, whose parent on the web is the document's wrapper
    /// with no box of its own (LAYOUT-214), the child of a layout transform, which <c>LayoutTransformControl</c> arranges
    /// at its own desired size, or a child whose length or minimum and margins fit the fixed height of its parent's room.
    /// </summary>
    private static bool Unhung(Control control) =>
        control.Parent is TopLevel || control.GetVisualParent() is LayoutTransformControl
        || (!LocalBindings.IsBound(control, Layoutable.HeightProperty) && !LocalBindings.IsBound(control, Layoutable.MinHeightProperty)
            && Room(control.GetVisualParent()) is var room
            && Math.Max(double.IsNaN(control.Height) ? 0 : control.Height, control.MinHeight) + control.Margin.Top + control.Margin.Bottom <= room);

    /// <summary>The height a parent's child is arranged in when the parent's own is fixed when the page is written: its length within its limits, less its padding and border; infinite otherwise.</summary>
    private static double Room(Visual? parent)
    {
        if (parent is not Layoutable box || double.IsNaN(box.Height) || LocalBindings.IsBound(box, Layoutable.HeightProperty)
            || LocalBindings.IsBound(box, Layoutable.MinHeightProperty) || LocalBindings.IsBound(box, Layoutable.MaxHeightProperty))
        {
            return double.PositiveInfinity;
        }

        var inset = box switch
        {
            Border border => border.Padding.Top + border.Padding.Bottom + border.BorderThickness.Top + border.BorderThickness.Bottom,
            Decorator decorator => decorator.Padding.Top + decorator.Padding.Bottom,
            global::Avalonia.Controls.Presenters.ContentPresenter presenter => presenter.Padding.Top + presenter.Padding.Bottom + presenter.BorderThickness.Top + presenter.BorderThickness.Bottom,
            TemplatedControl templated => templated.Padding.Top + templated.Padding.Bottom + templated.BorderThickness.Top + templated.BorderThickness.Bottom,
            _ => double.PositiveInfinity,
        };
        return Math.Max(box.MinHeight, Math.Min(box.Height, box.MaxHeight)) - inset;
    }

    private static bool OwnHeight(Control control) =>
        !double.IsNaN(control.Height) || control.MinHeight > 0
        || LocalBindings.IsBound(control, Layoutable.HeightProperty) || LocalBindings.IsBound(control, Layoutable.MinHeightProperty);

    /// <summary>
    /// The margins that center a stretched control in a slot narrower than its <c>MinWidth</c>, as Avalonia's arrange
    /// centers a stretched child larger than its slot (<c>Layoutable.ArrangeCore</c>), where CSS would start it at the
    /// slot's left: each side less half of what overhangs, the slot's width being the margins' percentage base (LAYOUT-139).
    /// A vertical stack's slot is its own width too, since a child's desired size never exceeds the size it was measured
    /// in (Avalonia 12.2.1 <c>Layoutable.MeasureCore</c>, <c>src/Avalonia.Base/Layout/Layoutable.cs:609-610</c>), so the
    /// stack's <c>Math.Max(finalSize.Width, child.DesiredSize.Width)</c> is its width and the child is centered on it (RANGES-181).
    /// A bound margin is the control's inline style, which a class's margins never override. A viewbox's child never
    /// overhangs: <c>Viewbox.ArrangeOverride</c> arranges it at its own desired size.
    /// </summary>
    public static string Overhang(Control control, ParentKind parent)
    {
        if (!(parent is ParentKind.Grid or ParentKind.Overlay or ParentKind.Dock or ParentKind.Single or ParentKind.Uniform
                || (parent == ParentKind.Column && control.GetVisualParent() is StackPanel { Orientation: Orientation.Vertical } stack && Bounded(stack)))
            || control.HorizontalAlignment != HorizontalAlignment.Stretch || !double.IsNaN(control.Width) || InAutoColumn(control) || BoundStyles.Margin(control) || SelfAlignment.Fitted(control))
        {
            return string.Empty;
        }

        var (left, right) = (control.Margin.Left, control.Margin.Right);
        if (BoxStyles.CentersByMaxWidth(control))
        {
            return Held(control, left, right);
        }

        var half = string.Create(CultureInfo.InvariantCulture, $"min(0px,calc((100% - {CssValues.Px(left + right + control.MinWidth)}) / 2))");
        return left == 0 && right == 0
            ? $"margin-inline:{half};"
            : $"margin-left:calc({CssValues.Px(left)} + {half});margin-right:calc({CssValues.Px(right)} + {half});";
    }

    /// <summary>
    /// The margins of a stretched control held between its <c>MinWidth</c> and its <c>MaxWidth</c>: centered in its slot,
    /// the parent's width less its margins, at the width its limits give it there, wider or narrower than the slot, as
    /// Avalonia's arrange centers a stretched child of another width than its slot (<c>Layoutable.ArrangeCore</c>) (LAYOUT-237).
    /// </summary>
    private static string Held(Control control, double left, double right)
    {
        var room = left + right == 0 ? "100%" : string.Create(CultureInfo.InvariantCulture, $"(100% - {CssValues.Px(left + right)})");
        var half = $"({room} - clamp({CssValues.Px(control.MinWidth)},{room},{CssValues.Px(control.MaxWidth)})) / 2";
        return left == 0 && right == 0
            ? $"margin-inline:calc({half});"
            : $"margin-left:calc({CssValues.Px(left)} + {half});margin-right:calc({CssValues.Px(right)} + {half});";
    }

    /// <summary>
    /// Whether a stack's width comes from outside it: stretched, in no <c>Auto</c> column and in no panel that measures its
    /// children with an infinite width (a horizontal stack, a wrap panel, a canvas), else Avalonia measures it so and it is
    /// as wide as its widest child (RANGES-181).
    /// </summary>
    private static bool Bounded(StackPanel stack) =>
        !double.IsNaN(stack.Width)
        || (stack.HorizontalAlignment == HorizontalAlignment.Stretch && !InAutoColumn(stack)
            && stack.GetVisualParent() is not (StackPanel { Orientation: Orientation.Horizontal } or WrapPanel or Canvas));

    /// <summary>Whether the control sits in a single <c>Auto</c> column of a grid, which is never narrower than the control's minimum.</summary>
    private static bool InAutoColumn(Control control) =>
        control.GetVisualParent() is Grid grid && Grid.GetColumnSpan(control) == 1 && Grid.GetColumn(control) is var column
        && column < grid.ColumnDefinitions.Count && grid.ColumnDefinitions[column].Width.IsAuto;
}

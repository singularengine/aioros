using Aioros.Avalonia.Html.Looks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// A scroll viewer's snap points (<c>HorizontalSnapPointsType</c>, <c>VerticalSnapPointsType</c> and their alignments) as CSS
/// scroll snapping: the viewer's element snaps on the axes it sets (<c>scroll-snap-type</c>, mandatory for both of Avalonia's
/// mandatory types), and the panel whose children give the snap points, the stack panel Avalonia reads them from, marks
/// them (<c>data-aioros-snap</c>) with the alignment, <c>MandatorySingle</c> stopping at each one as Avalonia's single
/// snapping does (<c>scroll-snap-stop:always</c>) (LAYOUT-132).
/// </summary>
internal static class ScrollSnaps
{
    public static string Type(ScrollViewer scroll)
    {
        var across = scroll.HorizontalSnapPointsType != SnapPointsType.None;
        var down = scroll.VerticalSnapPointsType != SnapPointsType.None;
        return across && down ? "scroll-snap-type:both mandatory;" : across ? "scroll-snap-type:x mandatory;" : down ? "scroll-snap-type:y mandatory;" : string.Empty;
    }

    /// <summary>The mark of the panel whose children are the snap points of the scroll viewer around it, with the rule it reads; empty for any other control.</summary>
    public static string Attribute(Control control, StyleSheet sheet)
    {
        if (control is not (StackPanel or VirtualizingStackPanel) || Viewer(control) is not { } scroll)
        {
            return string.Empty;
        }

        var horizontal = (control as StackPanel)?.Orientation ?? ((VirtualizingStackPanel)control).Orientation;
        var (type, alignment) = horizontal == global::Avalonia.Layout.Orientation.Horizontal
            ? (scroll.HorizontalSnapPointsType, scroll.HorizontalSnapPointsAlignment)
            : (scroll.VerticalSnapPointsType, scroll.VerticalSnapPointsAlignment);
        if (type == SnapPointsType.None)
        {
            return string.Empty;
        }

        var align = alignment switch { SnapPointsAlignment.Center => "center", SnapPointsAlignment.Far => "end", _ => "start" };
        var mark = align + (type == SnapPointsType.MandatorySingle ? " always" : string.Empty);
        var selector = $"[data-aioros-snap=\"{mark}\"]";
        sheet.AddRule("snap-" + mark.Replace(' ', '-'), $"{selector}>*,{selector}>.li>*{{scroll-snap-align:{align}{(type == SnapPointsType.MandatorySingle ? ";scroll-snap-stop:always" : string.Empty)}}}\n");
        return $" data-aioros-snap=\"{mark}\"";
    }

    /// <summary>The scroll viewer whose snap points the panel gives: the nearest around it with snap points, no other stack panel between them.</summary>
    private static ScrollViewer? Viewer(Control panel)
    {
        foreach (var ancestor in panel.GetVisualAncestors())
        {
            if (ancestor is ScrollViewer scroll)
            {
                return scroll.HorizontalSnapPointsType != SnapPointsType.None || scroll.VerticalSnapPointsType != SnapPointsType.None ? scroll : null;
            }

            if (ancestor is StackPanel or VirtualizingStackPanel)
            {
                return null;
            }
        }

        return null;
    }
}

using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A group box as Fluent's template lays it out (Avalonia 12.2.1 <c>Themes.Fluent/Controls/GroupBox.xaml</c>): a grid of
/// columns <c>6,Auto,*,6</c> and rows <c>Auto,Auto,*,6</c>, the header over the first two rows of the <c>Auto</c> column, so
/// the frame starts at the middle of the header, the content over the <c>Auto</c> and <c>*</c> columns of the third row
/// inside the padding, and the frame's top line cut where the header stands (<c>BorderGapMaskConverter</c>). The grid is a
/// CSS grid of the same tracks in the <c>fieldset</c>, whose legend is floated so it is one of the grid's items rather than
/// HTML's rendered legend (SEO-48): a header wider than the box widens its column past the box, and the content spans it,
/// as Avalonia's grid arranges an <c>Auto</c> column at its desired width.
/// </summary>
internal static class GroupBoxWriters
{
    private const double Gutter = 6;

    public static void Write(HtmlContext context, GroupBox group, ParentKind parent)
    {
        if (context.Plan.Planning && LocalBindings.IsBound(group, HeaderedContentControl.HeaderProperty))
        {
            context.Plan.Fail("GroupBox.Header is bound");
        }

        var style = context.Box(group, parent);
        style.Append(group.Margin == default ? "margin:0;" : string.Empty);
        style.Append(CultureInfo.InvariantCulture, $"{SelfAlignment.Floor(group)}display:grid;grid-template-columns:{CssValues.Px(Gutter)} auto minmax(0,1fr) {CssValues.Px(Gutter)};grid-template-rows:auto auto minmax(0,1fr) {CssValues.Px(Gutter)};border:0;padding:0;");
        context.Plan.Literal("<fieldset");
        context.Root(group, null, style);
        context.Plan.Literal(">");
        if (group.HeaderPresenter?.Child is { } header)
        {
            context.Plan.Literal($"<legend class=\"{context.Sheet.Class(null, new StringBuilder("float:left;position:relative;grid-area:1/2/3/3;padding:0 3px;width:calc-size(auto,round(up,size,1px));"))}\">");
            context.Write(header, ParentKind.Row);
            context.Plan.Literal("</legend>");
        }

        WriteFrame(context, group);
        if (group.Presenter is { Child: { } content } presenter)
        {
            var place = new StringBuilder("grid-area:3/2/4/4;min-width:0;min-height:0;");
            place.Append(group.Padding != default ? CssValues.Margin(group.Padding) : string.Empty);
            place.Append(Placement(context, presenter));
            context.Plan.Literal($"<div class=\"{context.Sheet.Class("c", place)}\">");
            context.Write(content, presenter.VerticalContentAlignment == VerticalAlignment.Stretch ? ParentKind.Single : ParentKind.Column);
            context.Plan.Literal("</div>");
        }

        context.Plan.Literal("</fieldset>");
    }

    /// <summary>
    /// The group's background over the three rows below the header's top, and its frame drawn in three parts around the
    /// header's column: the left gutter and the rest of the box with their top line, the header's column with only its
    /// bottom line, where the template's mask cuts the top line out across the header's width.
    /// </summary>
    private static void WriteFrame(HtmlContext context, GroupBox group)
    {
        var (thickness, radius) = (group.BorderThickness, group.CornerRadius);
        if (CssValues.Paint(group.Background) is { } background)
        {
            Part(context, $"grid-area:2/1/5/5;background:{background};{Corners(radius.TopLeft, radius.TopRight, radius.BottomRight, radius.BottomLeft)}");
        }

        if (thickness == default || CssValues.Brush(group.BorderBrush) is not { } brush)
        {
            return;
        }

        Part(context, $"grid-area:2/1/5/2;border:solid {brush};border-width:{Widths(thickness.Top, 0, thickness.Bottom, thickness.Left)};{Corners(radius.TopLeft, 0, 0, radius.BottomLeft)}");
        Part(context, $"grid-area:2/2/5/3;border:solid {brush};border-width:{Widths(0, 0, thickness.Bottom, 0)};");
        Part(context, $"grid-area:2/3/5/5;border:solid {brush};border-width:{Widths(thickness.Top, thickness.Right, thickness.Bottom, 0)};{Corners(0, radius.TopRight, radius.BottomRight, 0)}");
    }

    private static void Part(HtmlContext context, string style) =>
        context.Plan.Literal($"<div class=\"{context.Sheet.Class(null, new StringBuilder(style))}\" aria-hidden=\"true\"></div>");

    private static string Widths(double top, double right, double bottom, double left) =>
        $"{CssValues.Px(top)} {CssValues.Px(right)} {CssValues.Px(bottom)} {CssValues.Px(left)}";

    private static string Corners(double topLeft, double topRight, double bottomRight, double bottomLeft) =>
        (topLeft, topRight, bottomRight, bottomLeft) == (0, 0, 0, 0) ? string.Empty : $"border-radius:{Widths(topLeft, topRight, bottomRight, bottomLeft)};";

    /// <summary>
    /// Where the content presenter places its content in its slot: at the content's size, never more than the slot, where
    /// its <c>HorizontalContentAlignment</c> and <c>VerticalContentAlignment</c> say, and stretched on an axis they stretch,
    /// where the content's own alignment places it (<c>ContentPresenter.ArrangeOverride</c>); the template gives the
    /// presenter the group's padding as its margin, which its desired size counts, so an aligned content is arranged that
    /// much wider or taller than it wants (<see cref="AlignedContents.Grow"/>).
    /// </summary>
    private static string Placement(HtmlContext context, ContentPresenter presenter)
    {
        var across = presenter.HorizontalContentAlignment switch
        {
            HorizontalAlignment.Left => "align-items:flex-start;",
            HorizontalAlignment.Center => "align-items:safe center;",
            HorizontalAlignment.Right => "align-items:safe flex-end;",
            _ => string.Empty,
        };
        var down = presenter.VerticalContentAlignment switch
        {
            VerticalAlignment.Top => "justify-content:flex-start;",
            VerticalAlignment.Center => "justify-content:safe center;",
            VerticalAlignment.Bottom => "justify-content:safe flex-end;",
            _ => string.Empty,
        };
        context.Sheet.Align(across.Length == 0 ? null : presenter.Child);
        context.Sheet.Grow(presenter.Child, presenter.Margin, presenter.HorizontalContentAlignment, presenter.VerticalContentAlignment);
        return across + down;
    }
}

using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// Avalonia 12.2's <c>FlexPanel</c>, which follows the CSS flexible box model, written as a CSS flexbox: the panel's
/// direction, wrapping, alignments and gaps, and each child's <c>Flex</c> order, grow, shrink, basis and own alignment
/// (LAYOUT-103).
/// </summary>
internal static class FlexBoxes
{
    public static void Layout(FlexPanel flex, StringBuilder style)
    {
        style.Append(CultureInfo.InvariantCulture, $"flex-direction:{Direction(flex.Direction)};flex-wrap:{Wrap(flex.Wrap)};");
        style.Append(CultureInfo.InvariantCulture, $"justify-content:{Justify(flex.JustifyContent)};align-items:{Items(flex.AlignItems)};align-content:{Content(flex.AlignContent)};");
        style.Append(CultureInfo.InvariantCulture, $"column-gap:{CssValues.Px(flex.ColumnSpacing)};row-gap:{CssValues.Px(flex.RowSpacing)};");
    }

    public static string Item(Control child)
    {
        var order = Flex.GetOrder(child);
        var basis = Flex.GetBasis(child);
        var size = basis.Kind switch
        {
            FlexBasisKind.Absolute => CssValues.Px(basis.Value),
            FlexBasisKind.Relative => (basis.Value * 100).ToString("0.####", CultureInfo.InvariantCulture) + "%",
            _ => "auto",
        };
        return (order != 0 ? string.Create(CultureInfo.InvariantCulture, $"order:{order};") : string.Empty)
            + string.Create(CultureInfo.InvariantCulture, $"flex:{Number(Flex.GetGrow(child))} {Number(Flex.GetShrink(child))} {size};")
            + (Flex.GetAlignSelf(child) is { } self ? $"align-self:{Items(self)};" : string.Empty);
    }

    private static string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Direction(FlexDirection direction) => direction switch
    {
        FlexDirection.RowReverse => "row-reverse",
        FlexDirection.Column => "column",
        FlexDirection.ColumnReverse => "column-reverse",
        _ => "row",
    };

    private static string Wrap(FlexWrap wrap) => wrap switch
    {
        FlexWrap.Wrap => "wrap",
        FlexWrap.WrapReverse => "wrap-reverse",
        _ => "nowrap",
    };

    private static string Justify(FlexJustifyContent justify) => justify switch
    {
        FlexJustifyContent.FlexEnd => "flex-end",
        FlexJustifyContent.Center => "center",
        FlexJustifyContent.SpaceBetween => "space-between",
        FlexJustifyContent.SpaceAround => "space-around",
        FlexJustifyContent.SpaceEvenly => "space-evenly",
        _ => "flex-start",
    };

    private static string Items(FlexAlignItems align) => align switch
    {
        FlexAlignItems.FlexStart => "flex-start",
        FlexAlignItems.FlexEnd => "flex-end",
        FlexAlignItems.Center => "center",
        _ => "stretch",
    };

    private static string Content(FlexAlignContent align) => align switch
    {
        FlexAlignContent.FlexStart => "flex-start",
        FlexAlignContent.FlexEnd => "flex-end",
        FlexAlignContent.Center => "center",
        FlexAlignContent.SpaceBetween => "space-between",
        FlexAlignContent.SpaceAround => "space-around",
        FlexAlignContent.SpaceEvenly => "space-evenly",
        _ => "stretch",
    };
}

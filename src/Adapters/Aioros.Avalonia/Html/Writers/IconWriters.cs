using System.Globalization;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia.Controls.Documents;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>An <c>Icon</c> of the icon set, written as its SVG in the color it inherits or has of its own.</summary>
internal static class IconWriters
{
    public static void WriteIcon(HtmlContext context, Icon icon, ParentKind parent)
    {
        var style = context.Box(icon, parent, size: false);
        style.Append(CultureInfo.InvariantCulture, $"flex-shrink:0;fill:none;stroke:currentColor;stroke-width:{CssValues.Num(icon.StrokeWidth)};stroke-linecap:round;stroke-linejoin:round;");
        if (InheritedValues.Own(icon, TextElement.ForegroundProperty) && !LocalBindings.IsBound(icon, TextElement.ForegroundProperty) && CssValues.Brush(icon.Foreground) is { } foreground)
        {
            style.Append(CultureInfo.InvariantCulture, $"color:{foreground};");
        }

        context.Plan.Literal($"<svg viewBox=\"0 0 24 24\" aria-hidden=\"true\" width=\"{CssValues.Num(icon.Size)}\" height=\"{CssValues.Num(icon.Size)}\"");
        context.Root(icon, null, style, attributes: false);
        context.Plan.Literal(">");
        context.Plan.Value(icon, Icon.KindProperty, ValueFormat.Icon);
        context.Plan.Literal("</svg>");
    }
}

using System.Globalization;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// The parts of a color view Avalonia draws from bitmaps its code builds on a background thread, which a page may be
/// written before, drawn by CSS gradients instead. A color spectrum of hue and saturation, as a ring or a box, drawn by CSS gradients as Avalonia's bitmaps draw it, which
/// its code builds on a background thread and a page may be written before: hue around the ring clockwise from its right
/// (across the box from its left), saturation from the centre out (from the box's bottom up), both linear in sRGB between
/// the six hues as HSV is, so a conic or linear gradient of them under a white gradient is the same color at every point,
/// and the value as a black layer of its complement. Its selection ring stands where Avalonia places it on the color, and a
/// click posts its press (<c>p</c>, <see cref="Events.HandledEvents.Pressed"/>) and the server gives the spectrum the color at
/// that point (<see cref="Forms.ColorPicks"/>), as Avalonia's spectrum picks the color under the pointer; other components keep their template's parts. A color
/// slider is its track's gradient from its component's least to its greatest value (the other components forced as
/// <c>IsPerceptive</c> and <c>IsAlphaVisible</c> force them), its thumb where Avalonia's track places it, and a transparent
/// range input over them posting its value, as an app's own range control is written (RANGES-65).
/// </summary>
internal static class ColorPartWriters
{
    private const string Hues = "#ff0000,#ffff00,#00ff00,#00ffff,#0000ff,#ff00ff,#ff0000";

    public static bool Writes(ColorSpectrum spectrum) =>
        spectrum.Components == ColorSpectrumComponents.HueSaturation && spectrum.Shape is ColorSpectrumShape.Ring or ColorSpectrumShape.Box;

    public static void Write(HtmlContext context, ColorSpectrum spectrum, ParentKind parent)
    {
        if (context.Plan.Planning && Bound(spectrum))
        {
            context.Plan.Fail("a ColorSpectrum whose color is bound, which the plan does not draw");
        }

        ThemeLooks.ExpandTemplates(spectrum);
        var style = context.Box(spectrum, parent);
        style.Append("position:relative;container-type:size;");
        context.Plan.Literal("<div");
        context.Root(spectrum, "c", style);
        context.Plan.Literal(">");
        var hsv = spectrum.HsvColor;
        var ring = spectrum.Shape == ColorSpectrumShape.Ring;
        var surface = ring
            ? $"background:radial-gradient(closest-side,#ffffff,rgba(255,255,255,0)),conic-gradient(from 90deg,{Hues});border-radius:50%;"
            : $"background:linear-gradient(to top,#ffffff,rgba(255,255,255,0)),linear-gradient(to right,{Hues});";
        context.Plan.Literal(string.Create(CultureInfo.InvariantCulture,
            $"<div class=\"nht\" style=\"position:absolute;left:50%;top:50%;width:min(100cqw,100cqh);height:min(100cqw,100cqh);translate:-50% -50%;{surface}box-shadow:inset 0 0 0 100vmax rgba(0,0,0,{CssValues.Num(Math.Round(1 - hsv.V, 4))})\">"));
        if (spectrum.GetVisualDescendants().OfType<Panel>().FirstOrDefault(part => part.Name == "PART_SelectionEllipsePanel" && ReferenceEquals(part.TemplatedParent, spectrum)) is { } selection)
        {
            var (hue, saturation) = Fractions(spectrum);
            var (x, y) = ring
                ? (50 * (1 + (saturation * Math.Cos(hue * 2 * Math.PI))), 50 * (1 + (saturation * Math.Sin(hue * 2 * Math.PI))))
                : (hue * 100, (1 - saturation) * 100);
            var (width, height) = (Length(selection.Width, selection.Bounds.Width), Length(selection.Height, selection.Bounds.Height));
            context.Plan.Literal(string.Create(CultureInfo.InvariantCulture,
                $"<div class=\"nht\" style=\"position:absolute;left:calc({CssValues.Num(Math.Round(x, 3))}% - {CssValues.Px(width / 2)});top:calc({CssValues.Num(Math.Round(y, 3))}% - {CssValues.Px(height / 2)});width:{CssValues.Px(width)};height:{CssValues.Px(height)};display:grid;grid-template:minmax(0,1fr)/minmax(0,1fr)\">"));
            WriteShown(context, selection);
            context.Plan.Literal("</div>");
        }

        context.Plan.Literal("</div></div>");
    }

    /// <summary>The selection ring's parts, which Avalonia hides until its bitmaps are built.</summary>
    private static void WriteShown(HtmlContext context, Panel selection)
    {
        var shown = selection.IsVisible;
        selection.IsVisible = true;
        try
        {
            foreach (var child in selection.Children)
            {
                context.Write(child, ParentKind.Single);
            }
        }
        finally
        {
            selection.IsVisible = shown;
        }
    }

    /// <summary>The spectrum's hue and saturation as shares of its ranges, as Avalonia's spectrum places its selection ring.</summary>
    private static (double Hue, double Saturation) Fractions(ColorSpectrum spectrum)
    {
        var hsv = spectrum.HsvColor;
        var hue = spectrum.MaxHue > spectrum.MinHue ? (Math.Clamp(hsv.H, spectrum.MinHue, spectrum.MaxHue) - spectrum.MinHue) / (spectrum.MaxHue - spectrum.MinHue) : 0;
        var saturation = spectrum.MaxSaturation > spectrum.MinSaturation
            ? (Math.Clamp(hsv.S * 100, spectrum.MinSaturation, spectrum.MaxSaturation) - spectrum.MinSaturation) / (spectrum.MaxSaturation - spectrum.MinSaturation)
            : 0;
        return (hue, saturation);
    }

    private static double Length(double set, double laid) => double.IsNaN(set) ? laid : set;

    /// <summary>Whether the color it draws follows the model: its view's when it is a part of one, which binds it to the view's own.</summary>
    private static bool Bound(Control part) => part.TemplatedParent is ColorView view
        ? LocalBindings.IsBound(view, ColorView.ColorProperty) || LocalBindings.IsBound(view, ColorView.HsvColorProperty)
        : LocalBindings.IsBound(part, part is ColorSlider ? ColorSlider.ColorProperty : ColorSpectrum.ColorProperty)
            || LocalBindings.IsBound(part, part is ColorSlider ? ColorSlider.HsvColorProperty : ColorSpectrum.HsvColorProperty);

    public static void WriteSlider(HtmlContext context, ColorSlider slider, ParentKind parent)
    {
        if (context.Plan.Planning && Bound(slider))
        {
            context.Plan.Fail("a ColorSlider whose color is bound, which the plan does not draw");
        }

        ThemeLooks.ExpandTemplates(slider);
        var vertical = slider.Orientation == global::Avalonia.Layout.Orientation.Vertical;
        var style = context.Box(slider, parent);
        style.Append("position:relative;");
        context.Plan.Literal("<div");
        context.Root(slider, "c", style);
        context.Plan.Literal(">");
        var parts = slider.GetVisualDescendants().OfType<Control>().Where(part => ReferenceEquals(part.TemplatedParent, slider)).ToList();
        var corner = parts.OfType<Border>().Select(static border => border.CornerRadius).FirstOrDefault(static radius => radius != default);
        var checker = slider.ColorComponent == ColorComponent.Alpha ? ",repeating-conic-gradient(#cccccc 0 25%,#ffffff 0 50%) 0 0/8px 8px" : string.Empty;
        context.Plan.Literal(string.Create(CultureInfo.InvariantCulture, $"<div class=\"nht\" style=\"position:absolute;inset:0;border-radius:{BoxStyles.Corners(corner)};background:linear-gradient(to {(vertical ? "top" : MirroredFlows.Side("right", Placements.RightToLeft(slider)))},{string.Join(',', Stops(slider))}){checker}\"></div>"));
        if (parts.OfType<Thumb>().FirstOrDefault() is { } thumb)
        {
            var share = slider.Maximum > slider.Minimum ? Math.Clamp((slider.Value - slider.Minimum) / (slider.Maximum - slider.Minimum), 0, 1) : 0;
            var (width, height) = (Length(thumb.Width, thumb.Bounds.Width), Length(thumb.Height, thumb.Bounds.Height));
            var place = vertical
                ? $"left:calc(50% - {CssValues.Px(width / 2)});top:calc({CssValues.Num(Math.Round(1 - share, 4))} * (100% - {CssValues.Px(height)}))"
                : $"top:calc(50% - {CssValues.Px(height / 2)});{MirroredFlows.Side("left", Placements.RightToLeft(slider))}:calc({CssValues.Num(Math.Round(share, 4))} * (100% - {CssValues.Px(width)}))";
            context.Plan.Literal(string.Create(CultureInfo.InvariantCulture, $"<div class=\"nht\" style=\"position:absolute;{place};width:{CssValues.Px(width)};height:{CssValues.Px(height)};display:grid;grid-template:minmax(0,1fr)/minmax(0,1fr)\">"));
            context.Write(thumb, ParentKind.Single);
            context.Plan.Literal("</div>");
        }

        context.Sheet.AddRule("rgc", ".rgc{position:absolute;inset:0;width:100%;height:100%;margin:0;opacity:0;cursor:pointer}.rgc.rgv{writing-mode:vertical-lr;direction:rtl}\n");
        context.Plan.Literal("<input type=\"range\" name=\"f");
        context.Field(slider);
        context.Plan.Literal($"\" min=\"{CssValues.Num(slider.Minimum)}\" max=\"{CssValues.Num(slider.Maximum)}\" step=\"any\" value=\"");
        context.Plan.Value(slider, global::Avalonia.Controls.Primitives.RangeBase.ValueProperty, ValueFormat.CssNumber);
        context.Plan.Literal("\"" + ChangedFields.Dragged(slider, global::Avalonia.Controls.Primitives.RangeBase.ValueProperty) + $" class=\"rgc{(vertical ? " rgv" : string.Empty)}\"{RangeParts.Disabled(slider)}></div>");
    }

    /// <summary>The track's colors from the component's least value to its greatest, as Avalonia's slider renders its gradient.</summary>
    private static IEnumerable<string> Stops(ColorSlider slider)
    {
        var alpha = slider.ColorComponent == ColorComponent.Alpha || slider.IsAlphaVisible ? slider.HsvColor.A : 1;
        return slider.ColorModel == ColorModel.Rgba ? RgbStops(slider, (byte)Math.Round(alpha * 255)) : HsvStops(slider, alpha);
    }

    private static IEnumerable<string> RgbStops(ColorSlider slider, byte a)
    {
        var rgb = slider.Color;
        var (r, g, b) = slider.IsPerceptive ? ((byte)0, (byte)0, (byte)0) : (rgb.R, rgb.G, rgb.B);
        return slider.ColorComponent switch
        {
            ColorComponent.Component1 => [CssValues.Color(Color.FromArgb(a, 0, g, b)), CssValues.Color(Color.FromArgb(a, 255, g, b))],
            ColorComponent.Component2 => [CssValues.Color(Color.FromArgb(a, r, 0, b)), CssValues.Color(Color.FromArgb(a, r, 255, b))],
            ColorComponent.Component3 => [CssValues.Color(Color.FromArgb(a, r, g, 0)), CssValues.Color(Color.FromArgb(a, r, g, 255))],
            _ => [CssValues.Color(Color.FromArgb(0, rgb.R, rgb.G, rgb.B)), CssValues.Color(Color.FromArgb(255, rgb.R, rgb.G, rgb.B))],
        };
    }

    private static IEnumerable<string> HsvStops(ColorSlider slider, double alpha)
    {
        var hsv = slider.HsvColor;
        var (s, v) = slider.IsPerceptive ? (1d, 1d) : (hsv.S, hsv.V);
        return slider.ColorComponent switch
        {
            ColorComponent.Component1 => Enumerable.Range(0, 7).Select(step => Css(new HsvColor(alpha, step * 60, s, v))),
            ColorComponent.Component2 => [Css(new HsvColor(alpha, hsv.H, 0, v)), Css(new HsvColor(alpha, hsv.H, 1, v))],
            ColorComponent.Component3 => [Css(new HsvColor(alpha, hsv.H, s, 0)), Css(new HsvColor(alpha, hsv.H, s, 1))],
            _ => [Css(new HsvColor(0, hsv.H, hsv.S, hsv.V)), Css(new HsvColor(1, hsv.H, hsv.S, hsv.V))],
        };
    }

    private static string Css(HsvColor color) => CssValues.Color(color.ToRgb());
}

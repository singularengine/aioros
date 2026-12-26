using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// The color a click on a color spectrum picks, where the browser drew it (<see cref="Html.Writers.ColorPartWriters"/>):
/// its hue and saturation at that point of the ring or the box, centred in the spectrum as Avalonia sizes it, with the
/// value and the alpha it had, given to the spectrum as Avalonia's spectrum gives the color under the pointer, so the view
/// and what binds its color follow. The spectrum's own point-to-color map exists only once its bitmaps are built, so the
/// server reads the point as the browser drew it.
/// </summary>
internal static class ColorPicks
{
    public static bool Pick(ColorSpectrum spectrum, Point at, Size size)
    {
        var side = Math.Min(size.Width, size.Height);
        if (side <= 0 || !spectrum.IsEffectivelyEnabled)
        {
            return false;
        }

        var (dx, dy) = (at.X - (size.Width / 2), at.Y - (size.Height / 2));
        var hsv = spectrum.HsvColor;
        var (hue, saturation) = spectrum.Shape == ColorSpectrumShape.Ring
            ? (((Math.Atan2(dy, dx) / (2 * Math.PI)) + 1) % 1, Math.Min(1, Math.Sqrt((dx * dx) + (dy * dy)) / (side / 2)))
            : (Math.Clamp((dx / side) + 0.5, 0, 1), 1 - Math.Clamp((dy / side) + 0.5, 0, 1));
        spectrum.HsvColor = new HsvColor(hsv.A, spectrum.MinHue + (hue * (spectrum.MaxHue - spectrum.MinHue)),
            (spectrum.MinSaturation + (saturation * (spectrum.MaxSaturation - spectrum.MinSaturation))) / 100, hsv.V);
        return true;
    }
}

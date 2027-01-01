using System.Text;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// An image's bitmap fitted in its slot (<see cref="ImageSlots"/>), as Avalonia arranges and draws it:
/// <c>Image.ArrangeOverride</c> returns the source fitted to the room it is arranged in by <c>Stretch.CalculateSize</c>,
/// whatever its <c>StretchDirection</c>, which <c>Layoutable.ArrangeCore</c> makes its bounds, aligned in its slot (a
/// stretched one centered); <c>Image.Render</c> then draws the source scaled by <c>CalculateScaling</c> with the
/// direction into those bounds, centered and clipped (Avalonia 12.2.1 <c>src/Avalonia.Controls/Image.cs:96-153</c>,
/// <c>src/Avalonia.Base/Media/MediaExtensions.cs:19-118</c>, <c>src/Avalonia.Base/Layout/Layoutable.cs:665-740</c>). The
/// bitmap's box is the fitted size in the slot's container units (CSS Containment 3), aligned in the slot's grid, and its
/// pixels are placed with <c>object-fit</c>, padding and <c>object-view-box</c> from the source's size in <c>--iw</c> and
/// <c>--ih</c>.
/// </summary>
internal static class ImageFits
{
    /// <summary>The declarations of the bitmap: its fitted box, its alignment in the slot and how its pixels fill the box.</summary>
    public static string Fitted(Image image)
    {
        var style = new StringBuilder("min-width:0;min-height:0;max-width:none;max-height:none;");
        style.Append(image.Stretch switch
        {
            Stretch.None => "width:min(100cqw,var(--iw)*1px);height:min(100cqh,var(--ih)*1px);",
            Stretch.Uniform => "width:min(100cqw,100cqh*var(--iw)/var(--ih));height:min(100cqh,100cqw*var(--ih)/var(--iw));",
            _ => "width:100cqw;height:100cqh;",
        });
        style.Append(CultureInfo.InvariantCulture, $"justify-self:{Place(image.HorizontalAlignment)};align-self:{Place(image.VerticalAlignment)};");
        style.Append(Pixels(image.Stretch, image.StretchDirection));
        return style.ToString();
    }

    /// <summary>
    /// Whether how the image's pixels fill its box depends on its source's size in a way only a container query can state:
    /// <c>UniformToFill</c> that only shrinks covers its box while the box is no larger than the source on either axis and
    /// shows the source at its own size otherwise, so its source's size must be known when the page is written.
    /// </summary>
    public static bool Sized(Image image) => image.Stretch == Stretch.UniformToFill && image.StretchDirection == StretchDirection.DownOnly;

    /// <summary>The container query that shows a shrinking cover's source at its own size in a slot larger than the source on an axis (<see cref="Sized"/>).</summary>
    public static string Unshrunk(string name, double width, double height) =>
        $"@container (width > {CssValues.Px(width)}) or (height > {CssValues.Px(height)}){{.{name}{{object-fit:none}}}}\n";

    /// <summary>
    /// How the source fills the fitted box, as <c>Image.Render</c> scales it with its direction (<c>CalculateScaling</c>
    /// clamps the scale at 1 from below or above): with the scale both ways the fitted box holds the whole source
    /// (<c>contain</c>, <c>fill</c>), crops it (<c>cover</c>) or shows it at its own size (<c>none</c>); a uniform scale
    /// that only shrinks is <c>scale-down</c>; a scale that only grows shows the middle of a source larger than the box at
    /// its own size, the view box cut to the box; a fill that only shrinks pads a box larger than the source.
    /// </summary>
    private static string Pixels(Stretch stretch, StretchDirection direction) => (stretch, direction) switch
    {
        (Stretch.None, _) => "object-fit:none;",
        (Stretch.Uniform, StretchDirection.DownOnly) => "object-fit:scale-down;",
        (Stretch.Uniform, StretchDirection.UpOnly) => "object-fit:fill;" + Cut("min(100cqw,100cqh*var(--iw)/var(--ih))", "min(100cqh,100cqw*var(--ih)/var(--iw))"),
        (Stretch.Uniform, _) => "object-fit:contain;",
        (Stretch.Fill, StretchDirection.UpOnly) => "object-fit:fill;" + Cut("100cqw", "100cqh"),
        (Stretch.Fill, StretchDirection.DownOnly) => "object-fit:fill;padding:max(0px,(100cqh - var(--ih)*1px)/2) max(0px,(100cqw - var(--iw)*1px)/2);",
        (Stretch.Fill, _) => "object-fit:fill;",
        (_, StretchDirection.UpOnly) => "object-fit:cover;" + Cut("100cqw", "100cqh"),
        _ => "object-fit:cover;",
    };

    private static string Cut(string width, string height) =>
        $"object-view-box:inset(max(0px,(var(--ih)*1px - {height})/2) max(0px,(var(--iw)*1px - {width})/2));";

    private static string Place(HorizontalAlignment alignment) => alignment switch
    {
        HorizontalAlignment.Left => "start",
        HorizontalAlignment.Right => "end",
        _ => "center",
    };

    private static string Place(VerticalAlignment alignment) => alignment switch
    {
        VerticalAlignment.Top => "start",
        VerticalAlignment.Bottom => "end",
        _ => "center",
    };
}

using System.Text;
using Aioros.Avalonia.Html.Writers;
using Aioros.Avalonia.Plans;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// The slot an image's layout gives it, the element its bitmap is fitted in (<see cref="ImageFits"/>): a size container
/// as large as the room Avalonia arranges the image in. <c>Image.MeasureOverride</c> desires its source scaled by
/// <c>Stretch.CalculateSize</c> to the room it is measured with and its direction (the source's own size without room or
/// with <c>None</c>, the room's width or height scaled by the source's ratio with room on one axis, the largest fit with
/// room on both, never below the source where it only grows nor above it where it only shrinks), and
/// <c>Layoutable.ArrangeCore</c> arranges it in its slot, or in what it desires where it is aligned (Avalonia 12.2.1
/// <c>src/Avalonia.Controls/Image.cs:125-153</c>, <c>src/Avalonia.Base/Media/MediaExtensions.cs:19-118</c>,
/// <c>src/Avalonia.Base/Layout/Layoutable.cs:544-740</c>). So the slot is filled on an axis with room, the source's size
/// or ratio on an axis without (CSS Sizing 4 <c>aspect-ratio</c>, CSS Containment 2 <c>contain-intrinsic-size</c>), from
/// <c>--iw</c> and <c>--ih</c>, which a bound source's plan fills from its bitmap, so its classes are the same for every model.
/// </summary>
internal static class ImageSlots
{
    private const string Stretched = "stretch";

    /// <summary>The declarations of the slot, after its whole box (<see cref="BoxStyles.Outer"/>).</summary>
    public static string Of(Image image, ParentKind parent)
    {
        var across = Roomy(image, horizontal: true);
        var down = Roomy(image, horizontal: false);
        var wide = across && down && Desired(image, parent, horizontal: true);
        var tall = across && down && Desired(image, parent, horizontal: false);
        var ratio = false;
        var style = new StringBuilder("display:grid;container-type:size;");
        style.Append(Axis(image, new Room(true, across, down, wide, tall), ref ratio));
        style.Append(Axis(image, new Room(false, down, across, tall, wide), ref ratio));
        style.Append(ratio ? "aspect-ratio:var(--iw)/var(--ih);" : string.Empty);
        return style.ToString();
    }

    /// <summary>The image's room on an axis: whether it is measured with room there and across, and whether its parent sizes its slot by what it desires there or across.</summary>
    private readonly record struct Room(bool Horizontal, bool Given, bool GivenAcross, bool Wanted, bool WantedAcross);

    private static string Axis(Image image, Room room, ref bool ratio)
    {
        var horizontal = room.Horizontal;
        if (Own(image, horizontal))
        {
            return string.Empty;
        }

        if (image.Stretch == Stretch.None || (!room.Given && !room.GivenAcross))
        {
            return Natural(image, horizontal, room.Given);
        }

        if (!room.Given)
        {
            ratio = true;
            return Direction(image, horizontal);
        }

        if (room.Wanted)
        {
            ratio = true;
            return double.IsInfinity(horizontal ? image.MaxWidth : image.MaxHeight) ? Name(horizontal, "max-") + Slot(image, horizontal) + ";" : string.Empty;
        }

        if (MeasureRoom.Unbounded(image, horizontal))
        {
            return Name(horizontal, string.Empty) + Shrunk(image, horizontal, Fit(image, horizontal)) + ";";
        }

        var stretched = horizontal ? image.HorizontalAlignment == HorizontalAlignment.Stretch : image.VerticalAlignment == VerticalAlignment.Stretch;
        return (stretched && !room.WantedAcross ? string.Empty : Name(horizontal, string.Empty) + Shrunk(image, horizontal, Slot(image, horizontal)) + ";") + Intrinsic(image, horizontal);
    }

    /// <summary>
    /// The slot's length on an axis Avalonia sizes at the source's own (<c>None</c>, or no room on either axis): an intrinsic
    /// width, which a stretch still fills; the height set outright, as Chromium resolves container units only against a
    /// definite height, unless the image is stretched in room, which makes it definite.
    /// </summary>
    private static string Natural(Image image, bool horizontal, bool roomy) =>
        horizontal ? "contain-intrinsic-width:calc(var(--iw)*1px);"
        : roomy && image.VerticalAlignment == VerticalAlignment.Stretch ? "contain-intrinsic-height:calc(var(--ih)*1px);"
        : "height:calc(var(--ih)*1px);";

    /// <summary>The limit a direction puts on an axis the source's ratio gives: never above the source where it only shrinks, never below it where it only grows, less than the image's own minimum.</summary>
    private static string Direction(Image image, bool horizontal)
    {
        var source = Source(horizontal);
        var least = horizontal ? image.MinWidth : image.MinHeight;
        return image.StretchDirection switch
        {
            StretchDirection.DownOnly => Name(horizontal, "max-") + source + ";",
            StretchDirection.UpOnly => Name(horizontal, "min-") + (least > 0 ? $"max({CssValues.Px(least)},{source})" : source) + ";",
            _ => string.Empty,
        };
    }

    /// <summary>A length no more than the source's where the image only shrinks.</summary>
    private static string Shrunk(Image image, bool horizontal, string length) =>
        image.StretchDirection == StretchDirection.DownOnly ? $"min({(length == Stretched ? "100%" : length)},{Source(horizontal)})" : length;

    /// <summary>
    /// The slot's length where its parent sizes it by its content: what the image desires in the room the nearest bounding
    /// ancestor gives (<see cref="MeasureRoom.Bound"/>) within its own limits, as <c>MinMax</c> clamps it, a uniform source
    /// fitted to the room across where that is known too; the source's without a bounding ancestor.
    /// </summary>
    private static string Intrinsic(Image image, bool horizontal)
    {
        var room = Bounded(image, horizontal);
        var across = double.IsFinite(Known(image, !horizontal)) ? Known(image, !horizontal) : Bounded(image, !horizontal);
        var length = !double.IsFinite(room) ? Source(horizontal)
            : image.Stretch == Stretch.Uniform && double.IsFinite(across) ? $"min({CssValues.Px(room)},{CssValues.Px(across)}*{Ratio(horizontal)})"
            : CssValues.Px(room);
        return Name(horizontal, "contain-intrinsic-") + (double.IsFinite(room) ? Shrunk(image, horizontal, length) : length) + ";";
    }

    /// <summary>The room the nearest bounding ancestor gives the image on an axis, less its margins and within its own limits; NaN without one.</summary>
    private static double Bounded(Image image, bool horizontal)
    {
        var bound = MeasureRoom.Bound(image, horizontal) - (horizontal ? image.Margin.Left + image.Margin.Right : image.Margin.Top + image.Margin.Bottom);
        var min = LocalBindings.IsBound(image, horizontal ? Layoutable.MinWidthProperty : Layoutable.MinHeightProperty) ? 0 : horizontal ? image.MinWidth : image.MinHeight;
        var max = LocalBindings.IsBound(image, horizontal ? Layoutable.MaxWidthProperty : Layoutable.MaxHeightProperty) ? double.PositiveInfinity : horizontal ? image.MaxWidth : image.MaxHeight;
        return double.IsFinite(bound) ? Math.Max(Math.Min(Math.Max(0, bound), max), min) : double.NaN;
    }

    private static string Ratio(bool horizontal) => horizontal ? "var(--iw)/var(--ih)" : "var(--ih)/var(--iw)";

    /// <summary>The length the image desires on an axis its own maximum gives the room on: a uniform source fitted to both axes' rooms where the other is known too, else that room.</summary>
    private static string Fit(Image image, bool horizontal)
    {
        var room = CssValues.Px(Known(image, horizontal));
        return image.Stretch == Stretch.Uniform && Known(image, !horizontal) is var across && double.IsFinite(across)
            ? $"min({room},{CssValues.Px(across)}*{Ratio(horizontal)})"
            : room;
    }

    /// <summary>
    /// The room Avalonia measures the image with on an axis where its own values alone give it, as <c>MinMax</c> clamps
    /// them: its length, or its maximum where its parents give no room; NaN where the room comes from its parents or the model.
    /// </summary>
    private static double Known(Image image, bool horizontal)
    {
        var (length, min, max) = horizontal ? (image.Width, image.MinWidth, image.MaxWidth) : (image.Height, image.MinHeight, image.MaxHeight);
        var bound = horizontal
            ? LocalBindings.IsBound(image, Layoutable.WidthProperty) || LocalBindings.IsBound(image, Layoutable.MinWidthProperty) || LocalBindings.IsBound(image, Layoutable.MaxWidthProperty)
            : LocalBindings.IsBound(image, Layoutable.HeightProperty) || LocalBindings.IsBound(image, Layoutable.MinHeightProperty) || LocalBindings.IsBound(image, Layoutable.MaxHeightProperty);
        return bound ? double.NaN
            : !double.IsNaN(length) ? Math.Max(Math.Min(length, max), min)
            : double.IsFinite(max) && MeasureRoom.Unbounded(image, horizontal) ? Math.Max(max, min)
            : double.NaN;
    }

    /// <summary>Whether Avalonia measures the image with room along the axis: its own length or maximum there, or room from its parents (<see cref="MeasureRoom"/>).</summary>
    private static bool Roomy(Image image, bool horizontal) =>
        Own(image, horizontal) || double.IsFinite(horizontal ? image.MaxWidth : image.MaxHeight) || !MeasureRoom.Unbounded(image, horizontal);

    private static bool Own(Image image, bool horizontal) =>
        horizontal
            ? !double.IsNaN(image.Width) || LocalBindings.IsBound(image, Layoutable.WidthProperty)
            : !double.IsNaN(image.Height) || LocalBindings.IsBound(image, Layoutable.HeightProperty);

    /// <summary>Whether the image's parent sizes its slot on the axis by what the image desires there: a wrap panel along its lines, a dock panel's docked side across it.</summary>
    private static bool Desired(Image image, ParentKind parent, bool horizontal) => parent switch
    {
        ParentKind.Wrap => image.GetVisualParent() is WrapPanel { Orientation: var orientation } && (orientation == Orientation.Horizontal) == horizontal,
        ParentKind.Dock => image.GetVisualParent() is DockPanel dock && !(dock.LastChildFill && dock.Children[^1] == image)
            && DockPanel.GetDock(image) is var side && (side is Dock.Left or Dock.Right) == horizontal,
        _ => false,
    };

    private static string Source(bool horizontal) => horizontal ? "calc(var(--iw)*1px)" : "calc(var(--ih)*1px)";

    private static string Name(bool horizontal, string prefix) => prefix + (horizontal ? "width:" : "height:");

    /// <summary>The slot's room on an axis: its parent's less its margins, the stretch keyword where the model gives the margins (CSS Sizing 4).</summary>
    private static string Slot(Image image, bool horizontal)
    {
        if (BoundStyles.Margin(image))
        {
            return Stretched;
        }

        var sides = horizontal ? image.Margin.Left + image.Margin.Right : image.Margin.Top + image.Margin.Bottom;
        return sides == 0 ? "100%" : $"calc(100% - {CssValues.Px(sides)})";
    }
}

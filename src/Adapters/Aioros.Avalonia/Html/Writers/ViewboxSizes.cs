using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// The box of a viewbox whose child has a fixed size, as Avalonia arranges it: <c>Viewbox.ArrangeOverride</c> returns the
/// child's size times the scale <c>Stretch.CalculateScaling</c> gives for the room it is arranged in, which
/// <c>Layoutable.ArrangeCore</c> keeps within that room, so the box is the scaled child, never the slot. Each axis's room
/// is a length known when the page is written (its own length, or its maximum where its parent gives it none), its slot,
/// which only the browser knows, or none. The box is an <c>&lt;svg&gt;</c> whose view box gives it the child's ratio, so
/// with an automatic width and height CSS sizes it within its maximums by that ratio (CSS 2.1 §10.4, the table for
/// replaced elements), and a length on one axis gives the other its length by the ratio (§10.3.2, §10.6.2).
/// </summary>
internal static class ViewboxSizes
{
    /// <summary>Whether the model gives the viewbox a length or a limit, which only the plan writes per model, so the fit module reads it in the browser.</summary>
    public static bool Bound(Viewbox viewbox) =>
        LocalBindings.IsBound(viewbox, Layoutable.WidthProperty) || LocalBindings.IsBound(viewbox, Layoutable.HeightProperty)
        || LocalBindings.IsBound(viewbox, Layoutable.MinWidthProperty) || LocalBindings.IsBound(viewbox, Layoutable.MaxWidthProperty)
        || LocalBindings.IsBound(viewbox, Layoutable.MinHeightProperty) || LocalBindings.IsBound(viewbox, Layoutable.MaxHeightProperty);

    /// <summary>
    /// Whether the viewbox has a minimum in a room only the browser knows: its desired size is at least the minimum while
    /// its box is the scaled child, a footprint no CSS length makes up from a slot, so the fit module draws it.
    /// </summary>
    public static bool Floored(Viewbox viewbox) =>
        (viewbox.MinWidth > 0 || viewbox.MinHeight > 0) && (Room.For(viewbox, horizontal: true).Slot is not null || Room.For(viewbox, horizontal: false).Slot is not null);

    /// <summary>
    /// The declarations that size the viewbox's <c>&lt;svg&gt;</c> to its scaled child, after the box's own: its limits
    /// feed its room instead of bounding its box, since Avalonia's box may be smaller than its minimum.
    /// </summary>
    public static string Of(Viewbox viewbox, Size child, ParentKind parent)
    {
        const string Reset = "min-width:0;max-width:none;min-height:0;max-height:none;";
        if (child.Width <= 0 || child.Height <= 0)
        {
            return Reset + "width:0;height:0;";
        }

        var across = Room.For(viewbox, horizontal: true);
        var down = Room.For(viewbox, horizontal: false);
        return Reset + (across.Slot is null && down.Slot is null
            ? Placed(viewbox, parent, Known(viewbox, child, across, down))
            : Slotted(viewbox, child, across, down)) + Centered(viewbox, parent);
    }

    /// <summary>
    /// Whether a dock panel docks the viewbox along the axis: <c>DockPanel</c> measures it there with the room its earlier
    /// children leave and arranges it at its desired length, while the web's track on that side is sized by its content,
    /// which gives no room to read (a percentage of an auto track is cyclic), so the viewbox takes its scaled child's
    /// length there.
    /// </summary>
    public static bool Docked(Viewbox viewbox, bool horizontal) =>
        viewbox.Parent is DockPanel dock
        && !(dock.LastChildFill && ReferenceEquals(dock.Children.LastOrDefault(), viewbox))
        && DockPanel.GetDock(viewbox) is var side
        && (horizontal ? side is Dock.Left or Dock.Right : side is Dock.Top or Dock.Bottom);

    /// <summary>
    /// The place of a stretched viewbox in its slot: <c>Layoutable.ArrangeCore</c> centers the scaled child's size it
    /// arranges at, so a stretched axis is centered rather than filled (a column's main axis keeps the box's own height,
    /// its desired size made up by margins), except in another viewbox, which arranges its child at its desired size.
    /// </summary>
    private static string Centered(Viewbox viewbox, ParentKind parent)
    {
        var across = viewbox.HorizontalAlignment == HorizontalAlignment.Stretch;
        var down = viewbox.VerticalAlignment == VerticalAlignment.Stretch && double.IsNaN(viewbox.Height);
        var (horizontal, vertical) = SelfAlignment.Fitted(viewbox) ? (string.Empty, "flex:none;") : parent switch
        {
            ParentKind.Column => ("align-self:center;", "flex:none;"),
            ParentKind.Single => ("align-self:center;", "flex:none;margin-top:auto;margin-bottom:auto;"),
            ParentKind.Row or ParentKind.Wrap => (string.Empty, "align-self:center;"),
            ParentKind.Overlay or ParentKind.Dock or ParentKind.Uniform or ParentKind.Grid => ("justify-self:center;", "align-self:center;"),
            _ => (string.Empty, string.Empty),
        };
        return (across ? horizontal : string.Empty) + (down ? vertical : string.Empty);
    }

    /// <summary>The box of a viewbox whose room is known on each axis, or none: the child scaled as <c>Stretch.CalculateScaling</c> scales it, within the room.</summary>
    private static Size Known(Viewbox viewbox, Size child, Room across, Room down)
    {
        var direction = viewbox.StretchDirection;
        if (across.Open && down.Open)
        {
            return child;
        }

        if (viewbox.Stretch != Stretch.Uniform && !across.Open && !down.Open)
        {
            return new(Filled(across.Length, child.Width, direction), Filled(down.Length, child.Height, direction));
        }

        var scale = Clamp(Math.Min(across.Scale(child.Width), down.Scale(child.Height)), direction);
        return new(Math.Min(child.Width * scale, across.Length), Math.Min(child.Height * scale, down.Length));
    }

    /// <summary>The box of a viewbox whose room is its slot on an axis, which only the browser knows.</summary>
    private static string Slotted(Viewbox viewbox, Size child, Room across, Room down)
    {
        var direction = viewbox.StretchDirection;
        if (viewbox.Stretch != Stretch.Uniform && !across.Open && !down.Open)
        {
            return $"width:{Filled(across, child.Width, direction)};height:{Filled(down, child.Height, direction)};";
        }

        if (across.Slot is { } width && down.Slot is { } height)
        {
            return "width:auto;height:auto;" + direction switch
            {
                StretchDirection.DownOnly => $"max-width:min({CssValues.Px(child.Width)},{width});max-height:min({CssValues.Px(child.Height)},{height});",
                StretchDirection.UpOnly => $"max-width:{width};max-height:{height};min-width:min({CssValues.Px(child.Width)},{width});min-height:min({CssValues.Px(child.Height)},{height});",
                _ => $"max-width:{width};max-height:{height};",
            };
        }

        return across.Slot is not null
            ? Driven("width", "height", across.Slot, down, child.Width, child.Height, direction)
            : Driven("height", "width", down.Slot!, across, child.Height, child.Width, direction);
    }

    /// <summary>
    /// A box whose room is a slot on one axis and a length or none on the other: the slot's axis is the smaller of the
    /// slot and the child scaled into the length, the other follows by the ratio. The length is the axis's own and the
    /// slot its maximum, so a parent sized by its content takes the length from it, where a percentage of that parent
    /// would give it none (CSS Sizing 3, cyclic percentages), as Avalonia measures the parent from the viewbox (MEDIA-55).
    /// </summary>
    private static string Driven(string axis, string other, string slot, Room fixedRoom, double length, double otherLength, StretchDirection direction)
    {
        var bound = fixedRoom.Open ? double.PositiveInfinity : fixedRoom.Length / otherLength;
        var scaled = direction == StretchDirection.DownOnly ? Math.Min(1, bound) : bound;
        var driven = double.IsFinite(scaled) ? $"min({CssValues.Px(length * scaled)},{slot})" : slot;
        if (direction != StretchDirection.UpOnly)
        {
            return double.IsFinite(scaled) ? $"{axis}:{CssValues.Px(length * scaled)};max-{axis}:{slot};{other}:auto;" : $"{axis}:{slot};{other}:auto;";
        }

        var floor = fixedRoom.Open ? CssValues.Px(otherLength) : CssValues.Px(Math.Min(otherLength, fixedRoom.Length));
        return $"{axis}:min({slot},max({CssValues.Px(length)},{driven}));{other}:auto;min-{other}:{floor};" + (fixedRoom.Open ? string.Empty : $"max-{other}:{CssValues.Px(fixedRoom.Length)};");
    }

    /// <summary>A filling or covering viewbox's length on an axis with room: the room, or the child's length where it only shrinks and fits.</summary>
    private static string Filled(Room room, double length, StretchDirection direction) =>
        room.Slot is { } slot
            ? direction == StretchDirection.DownOnly ? $"min({CssValues.Px(length)},{slot})" : slot
            : CssValues.Px(Filled(room.Length, length, direction));

    private static double Filled(double room, double length, StretchDirection direction) =>
        direction == StretchDirection.DownOnly ? Math.Min(length, room) : room;

    /// <summary>
    /// A box whose size is known when the page is written, and the margins that make up the room Avalonia gives it in its
    /// parent: its desired size is its own length, or the scaled child, within its limits (<c>Layoutable.MeasureCore</c>),
    /// and the box is placed in that room by its alignment, centered where it is stretched. A single child placed by auto
    /// margins keeps them, its box centered or at the bottom of its parent's height, unless it is another viewbox's child,
    /// arranged at its desired size.
    /// </summary>
    private static string Placed(Viewbox viewbox, ParentKind parent, Size box)
    {
        var (width, height) = (box.Width, box.Height);
        var lengths = Lengths(width, height);
        if (BoundStyles.Margin(viewbox))
        {
            return lengths;
        }

        var (left, right) = Split(Room.Desired(viewbox, horizontal: true, width) - width, viewbox.HorizontalAlignment switch
        {
            HorizontalAlignment.Left => 0,
            HorizontalAlignment.Right => 1,
            _ => 0.5,
        });
        var (top, bottom) = Split(Room.Desired(viewbox, horizontal: false, height) - height, viewbox.VerticalAlignment switch
        {
            VerticalAlignment.Top => 0,
            VerticalAlignment.Bottom => 1,
            _ => 0.5,
        });
        var margin = viewbox.Margin;
        var css = new StringBuilder(lengths);
        if (left + right > 0)
        {
            css.Append(CultureInfo.InvariantCulture, $"margin-left:{CssValues.Px(margin.Left + left)};margin-right:{CssValues.Px(margin.Right + right)};");
        }

        if (top + bottom > 0 && (parent != ParentKind.Single || viewbox.VerticalAlignment == VerticalAlignment.Top || SelfAlignment.Fitted(viewbox)))
        {
            css.Append(CultureInfo.InvariantCulture, $"margin-top:{CssValues.Px(margin.Top + top)};margin-bottom:{CssValues.Px(margin.Bottom + bottom)};");
        }

        return css.ToString();
    }

    private static (double Before, double After) Split(double extra, double place) =>
        extra > 0.01 ? (extra * place, extra * (1 - place)) : (0, 0);

    private static double Clamp(double scale, StretchDirection direction) =>
        !double.IsFinite(scale) ? 1 : direction switch
        {
            StretchDirection.DownOnly => Math.Min(scale, 1),
            StretchDirection.UpOnly => Math.Max(scale, 1),
            _ => scale,
        };

    private static string Lengths(double width, double height) =>
        string.Create(CultureInfo.InvariantCulture, $"width:{CssValues.Px(width)};height:{CssValues.Px(height)};");

    /// <summary>
    /// The room Avalonia measures and arranges a viewbox in along an axis: a length known when the page is written (its
    /// own, between its limits, or its maximum where its parent gives it no bound), its slot less its margins and within
    /// its limits, or none (<see cref="Open"/>), as <c>Layoutable.MeasureCore</c> constrains the room by its limits.
    /// </summary>
    private readonly record struct Room(double Length, string? Slot)
    {
        public bool Open => Slot is null && double.IsPositiveInfinity(Length);

        public double Scale(double length) => double.IsPositiveInfinity(Length) ? double.PositiveInfinity : Length / length;

        /// <summary>The viewbox's desired length along an axis: its own length or its box's, within its limits, the minimum winning.</summary>
        public static double Desired(Viewbox viewbox, bool horizontal, double box)
        {
            var own = horizontal ? viewbox.Width : viewbox.Height;
            var length = Math.Min(double.IsNaN(own) ? box : own, horizontal ? viewbox.MaxWidth : viewbox.MaxHeight);
            return Math.Max(length, horizontal ? viewbox.MinWidth : viewbox.MinHeight);
        }

        public static Room For(Viewbox viewbox, bool horizontal)
        {
            var own = horizontal ? viewbox.Width : viewbox.Height;
            var min = horizontal ? viewbox.MinWidth : viewbox.MinHeight;
            var max = horizontal ? viewbox.MaxWidth : viewbox.MaxHeight;
            if (!double.IsNaN(own))
            {
                return new(Math.Max(min, Math.Min(own, max)), null);
            }

            if (MeasureRoom.Unbounded(viewbox, horizontal) || Docked(viewbox, horizontal))
            {
                return new(double.IsFinite(max) ? Math.Max(min, max) : double.PositiveInfinity, null);
            }

            var sides = BoundStyles.Margin(viewbox) ? 0 : horizontal ? viewbox.Margin.Left + viewbox.Margin.Right : viewbox.Margin.Top + viewbox.Margin.Bottom;
            var slot = sides == 0 ? "100%" : $"calc(100% - {CssValues.Px(sides)})";
            slot = double.IsFinite(max) ? $"min({CssValues.Px(max)},{slot})" : slot;
            return new(double.NaN, min > 0 ? $"max({CssValues.Px(min)},{slot})" : slot);
        }
    }
}

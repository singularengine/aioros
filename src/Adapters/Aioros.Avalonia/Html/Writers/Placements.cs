using System.Globalization;
using Aioros.Avalonia.Html.Looks;
using Aioros.Markup;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// Where an anchored popover sits, as Avalonia's popup positioner places a popup: the placement as a CSS
/// <c>position-area</c> (centered on the anchor's side, or aligned with one of its edges), the offset toward the anchor as
/// the margin on the anchor's side (Avalonia moves the popup by its offsets whatever the side, so an offset of 4 below is a
/// 4 px gap and above a 4 px overlap), the offset across as a <c>translate</c>, and fallbacks that flip the popover to the
/// other side when it would leave the view, as Avalonia's constraint adjustment flips it: a popover aligned with one of
/// its anchor's edges flips across first, to the anchor's other edge, then to the other side, as the default
/// <c>PopupPositionerConstraintAdjustment</c> flips on X and on Y apart (<c>ManagedPopupPositioner</c>, NAVIGATION-145). A popup's collision padding
/// (<c>a:Web.CollisionPadding</c>) is the inset of the edges its area shares with the viewport across its side, so it
/// shifts along its anchor no nearer to them, as Radix Popper's <c>shift</c> with <c>padding</c>. A popup that flows right
/// to left, as it inherits from its target, has its anchor point and gravity swapped left for right before it is placed
/// (<c>PopupPositionerExtensions.Update</c>, Avalonia 12.2.1 <c>src/Avalonia.Controls/Primitives/PopupPositioning/IPopupPositioner.cs:545-569</c>),
/// its offsets kept physical, where a CSS position area keeps its physical sides under <c>dir="rtl"</c>: its area and side
/// are swapped the same way (NAVIGATION-157).
/// </summary>
internal static class Placements
{
    public static string Of(PlacementMode placement, double horizontal, double vertical, PopupAnchor anchor = PopupAnchor.None, PopupGravity gravity = PopupGravity.None, Thickness room = default, double padding = 0, bool mirrored = false)
    {
        var (area, side) = Area(placement, anchor, gravity);
        (area, side) = mirrored ? (Swapped(area), side is null ? null : MirroredFlows.Side(side, mirrored: true)) : (area, side);
        var (gap, across) = side switch
        {
            "top" => (room.Bottom - vertical, horizontal),
            "bottom" => (room.Top + vertical, horizontal),
            "left" => (room.Right - horizontal, vertical),
            "right" => (room.Left + horizontal, vertical),
            _ => (0d, 0d),
        };
        var css = $"position-area:{area};";
        if (side is null)
        {
            return css + Translate(horizontal, vertical);
        }

        var margin = side switch
        {
            "top" => "bottom",
            "bottom" => "top",
            "left" => "right",
            _ => "left",
        };
        css += gap == 0 ? string.Empty : $"margin-{margin}:{CssValues.Px(gap)};";
        css += side is "top" or "bottom" ? Translate(across, 0) + Fallbacks(area, "flip-block", "flip-inline") : Translate(0, across) + Fallbacks(area, "flip-inline", "flip-block");
        return css + Padded(area, side, padding);
    }

    public static string Of(Popup popup) => Of(popup.Placement, popup.HorizontalOffset, popup.VerticalOffset, popup.PlacementAnchor, popup.PlacementGravity, padding: Web.GetCollisionPadding(popup), mirrored: RightToLeft(popup));

    /// <summary>A flyout's place: its popup inherits its flow from the target it is shown at (<c>PopupFlyoutBase.ShowAtCore</c>, <c>Popup.SetPopupParent</c>).</summary>
    public static string Of(PopupFlyoutBase flyout, Control target) => Of(flyout.Placement, flyout.HorizontalOffset, flyout.VerticalOffset, flyout.PlacementAnchor, flyout.PlacementGravity, mirrored: RightToLeft(target));

    /// <summary>Whether a popup shown from the control flows right to left, so its placement is mirrored.</summary>
    public static bool RightToLeft(Control control) => control.FlowDirection == global::Avalonia.Media.FlowDirection.RightToLeft;

    /// <summary>A position area with its left and right sides swapped.</summary>
    private static string Swapped(string area) => string.Join(' ', area.Split(' ').Select(static token => token switch
    {
        "left" => "right",
        "right" => "left",
        "span-left" => "span-right",
        "span-right" => "span-left",
        _ => token,
    }));

    private static string Fallbacks(string area, string side, string across) =>
        area.Contains(" span-", StringComparison.Ordinal)
            ? $"position-try-fallbacks:{across},{side},{side} {across};"
            : $"position-try-fallbacks:{side};";

    private static string Padded(string area, string side, double padding)
    {
        if (padding <= 0)
        {
            return string.Empty;
        }

        var edges = side is "top" or "bottom" ? (First: "left", Second: "right") : (First: "top", Second: "bottom");
        var shared = new[] { edges.First, edges.Second }.Where(edge => !area.Contains(" span-", StringComparison.Ordinal) || area.EndsWith(" span-" + edge, StringComparison.Ordinal));
        return string.Concat(shared.Select(edge => $"{edge}:{CssValues.Px(padding)};"));
    }

    private static string Translate(double x, double y) =>
        x == 0 && y == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"translate:{CssValues.Px(x)} {CssValues.Px(y)};");

    private static (string Area, string? Side) Area(PlacementMode placement, PopupAnchor anchor, PopupGravity gravity) => placement switch
    {
        PlacementMode.Top => ("top", "top"),
        PlacementMode.Left => ("left", "left"),
        PlacementMode.Right => ("right", "right"),
        PlacementMode.Center => ("center", null),
        PlacementMode.TopEdgeAlignedLeft => ("top span-right", "top"),
        PlacementMode.TopEdgeAlignedRight => ("top span-left", "top"),
        PlacementMode.BottomEdgeAlignedLeft or PlacementMode.Pointer => ("bottom span-right", "bottom"),
        PlacementMode.BottomEdgeAlignedRight => ("bottom span-left", "bottom"),
        PlacementMode.LeftEdgeAlignedTop => ("left span-bottom", "left"),
        PlacementMode.LeftEdgeAlignedBottom => ("left span-top", "left"),
        PlacementMode.RightEdgeAlignedTop => ("right span-bottom", "right"),
        PlacementMode.RightEdgeAlignedBottom => ("right span-top", "right"),
        PlacementMode.AnchorAndGravity => Gravity(anchor, gravity),
        _ => ("bottom", "bottom"),
    };

    /// <summary>
    /// A placement given by an anchor point and a gravity, axis by axis as <c>ManagedPopupPositioner</c> places it: the
    /// popup starts at the anchor point on the anchor's edge and grows the way its gravity points, so a gravity toward the
    /// edge's outside takes the area beyond it (<c>right</c>) and one toward the anchor spans it from that edge
    /// (<c>span-left</c>); the side is the one the popup lies beyond, the vertical one first.
    /// </summary>
    private static (string Area, string? Side) Gravity(PopupAnchor anchor, PopupGravity gravity)
    {
        var vertical = Axis(Pick(anchor.HasFlag(PopupAnchor.Top), "top", anchor.HasFlag(PopupAnchor.Bottom), "bottom"), Pick(gravity.HasFlag(PopupGravity.Top), "top", gravity.HasFlag(PopupGravity.Bottom), "bottom"));
        var horizontal = Axis(Pick(anchor.HasFlag(PopupAnchor.Left), "left", anchor.HasFlag(PopupAnchor.Right), "right"), Pick(gravity.HasFlag(PopupGravity.Left), "left", gravity.HasFlag(PopupGravity.Right), "right"));
        var side = vertical is "top" or "bottom" ? vertical : horizontal is "left" or "right" ? horizontal : null;
        return (vertical == horizontal ? vertical : $"{vertical} {horizontal}", side);
    }

    /// <summary>The area on one axis: beyond the anchor's edge where the gravity points past it, spanning the anchor from it where the gravity points back, centered otherwise.</summary>
    private static string Axis(string? edge, string? toward) => (edge, toward) switch
    {
        (null, _) or (_, null) => "center",
        _ when edge == toward => edge,
        _ => "span-" + toward,
    };

    private static string? Pick(bool first, string firstValue, bool second, string secondValue) => first ? firstValue : Fallback(second, secondValue);

    private static string? Fallback(bool second, string secondValue) => second ? secondValue : null;
}

using Avalonia;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// Where a control's place on the page is mirrored: Avalonia draws a right-to-left subtree through one mirror matrix at the
/// visual where the flow changes (<c>Visual.InvalidateMirrorTransform</c>, Avalonia 12.2.1
/// <c>src/Avalonia.Base/Visual.cs:840-861</c>), composed before that visual's own render transform
/// (<c>Visual.Composition.cs:165-178</c>, <c>ImmediateRenderer.cs:56</c>, <c>VisualExtensions.cs:271-287</c>), so a
/// control's offset in its parent (its canvas place, its relative panel anchors, its margin) and its render transform are
/// taken in its parent's space, mirrored when the parent flows right to left, whatever the control's own direction. CSS
/// keeps <c>left</c>, <c>right</c>, anchor sides, position areas and transforms physical under <c>dir="rtl"</c>, and maps
/// an inline inset or margin by the element's own direction (CSS Logical Properties 1 §4), so these are mirrored where the
/// page is written: the sides swapped, a transform conjugated by the mirror.
/// </summary>
internal static class MirroredFlows
{
    /// <summary>Whether the control is placed in a mirrored space: its visual parent flows right to left.</summary>
    public static bool Mirrored(Visual control) => control.GetVisualParent() is { FlowDirection: FlowDirection.RightToLeft };

    /// <summary>Whether the control flows otherwise than its parent, so CSS maps its inline sides opposite to the parent's.</summary>
    public static bool Turned(Visual control) => control.FlowDirection != (control.GetVisualParent()?.FlowDirection ?? FlowDirection.LeftToRight);

    /// <summary>The physical side a side of the parent's space lands on: left and right swapped where it is mirrored.</summary>
    public static string Side(string side, bool mirrored) => !mirrored ? side : side switch
    {
        "left" => "right",
        "right" => "left",
        _ => side,
    };

    /// <summary>
    /// A CSS transform drawn in a mirrored space: <c>S·T·S</c> with <c>S = scale(-1,1)</c>, which with the origin mirrored
    /// across the box (<see cref="Origin"/>) is the mirror <c>M·T·M</c> Avalonia composes, as <c>M = translate(w,0)·S</c>.
    /// </summary>
    public static string Transform(string transform, bool mirrored) => !mirrored || transform is "none" ? transform : $"scale(-1,1) {transform} scale(-1,1)";

    /// <summary>The control's transform origin as a declaration, mirrored where its space is; none at its center, CSS's default as Avalonia's.</summary>
    public static string OriginOf(Visual control, bool mirrored) =>
        control.RenderTransformOrigin == RelativePoint.Center ? string.Empty : $"transform-origin:{Origin(control.RenderTransformOrigin, mirrored)};";

    /// <summary>The format of a bound margin's inline sides: its right side first on a control that flows otherwise than its parent (<see cref="CssValues.Margin(string, string, string, string, bool)"/>).</summary>
    public static Plans.ValueFormat MarginFormat(Visual control) => Turned(control) ? Plans.ValueFormat.TurnedInlineThickness : Plans.ValueFormat.InlineThickness;

    /// <summary>A transform origin in a mirrored space: its distance from the box's left edge taken from its right edge.</summary>
    public static string Origin(RelativePoint origin, bool mirrored)
    {
        if (!mirrored)
        {
            return CssValues.Origin(origin);
        }

        var x = origin.Unit == RelativeUnit.Relative ? $"{CssValues.Num(100 - (origin.Point.X * 100))}%" : $"calc(100% - {CssValues.Px(origin.Point.X)})";
        var y = origin.Unit == RelativeUnit.Relative ? $"{CssValues.Num(origin.Point.Y * 100)}%" : CssValues.Px(origin.Point.Y);
        return $"{x} {y}";
    }
}

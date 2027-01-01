using System.Globalization;
using Aioros.Avalonia.Html.Looks;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// A stack panel whose <c>Spacing</c> is negative, which overlaps its children as Avalonia's <c>StackPanel</c> does: its
/// arrange moves each visible child after the first by the one before it plus the spacing, and its measure adds the
/// spacing between them (Avalonia 12.2.1 <c>src/Avalonia.Controls/StackPanel.cs:276-293</c>, <c>:322-337</c>), so a
/// spacing of -6 draws each child 6 px over the one before and the stack 6 px shorter per child. CSS <c>gap</c> cannot be
/// negative, so every child but the first takes the spacing as its leading logical margin (<c>margin-inline-start</c>
/// across, <c>margin-block-start</c> down, the end sides in a reversed stack), which a right-to-left flow puts on the
/// right, as Avalonia mirrors the stack there (LAYOUT-302). The rule has no specificity, so a child's own margin wins and
/// adds the spacing through <c>--so</c> (<see cref="Leading"/>); items and tooltip hosts written <c>display:contents</c>
/// pass the margin to the element they hold. A child whose <c>dir</c> differs from its stack's, matched with <c>:dir()</c>,
/// takes the spacing on its inline end, the stack's leading side (LAYOUT-305).
/// </summary>
internal static class StackOverlaps
{
    private const string Contents = ":is(.li,.tip,[style*=\"display:contents\"])";

    /// <summary>The class, with its rule, that overlaps a stack panel's children by its negative spacing; none for another panel or a spacing of zero or more.</summary>
    public static string? Class(Panel? panel, StyleSheet sheet)
    {
        if (panel is not StackPanel { Spacing: < 0 } stack)
        {
            return null;
        }

        var row = stack.Orientation == Orientation.Horizontal;
        var reverse = stack is ReversibleStackPanel { ReverseOrder: true };
        var name = string.Create(CultureInfo.InvariantCulture, $"so{(row ? "r" : "c")}{(reverse ? "x" : string.Empty)}{CssValues.Num(-stack.Spacing).Replace('.', '_')}");
        var length = CssValues.Px(stack.Spacing);
        var side = (row ? "margin-inline-" : "margin-block-") + (reverse ? "end" : "start");
        var turned = row ? $":where({Followers(name, ":dir(ltr)", ":dir(rtl)")},{Followers(name, ":dir(rtl)", ":dir(ltr)")}){{{side}:0px;{Opposite(side)}:{length}}}" : string.Empty;
        sheet.AddRule(name, $":where(.{name}>*,.{name}>{Contents}>*,.{name}>{Contents}>{Contents}>*){{--so:0px}}:where({Followers(name, string.Empty, string.Empty)}){{--so:{length};{side}:{length}}}{turned}\n");
        return name;
    }

    private static string Followers(string name, string stack, string child) =>
        $".{name}{stack}>*+*{child},.{name}{stack}>*+{Contents}>*{child},.{name}{stack}>*+{Contents}>{Contents}>*{child}";

    private static string Opposite(string side) => side.EndsWith("start", StringComparison.Ordinal) ? side[..^5] + "end" : side[..^3] + "start";

    /// <summary>
    /// A control's margin from its sides as CSS lengths (<see cref="CssValues.Margin(string, string, string, string)"/>), its
    /// leading side adding the spacing of the overlapping stack it is a child of, which is zero for the stack's first child.
    /// </summary>
    public static string Margin(Control control, string top, string right, string bottom, string left)
    {
        var turned = MirroredFlows.Turned(control);
        return Side(control)?.Edge switch
        {
            "left" => CssValues.Margin(top, right, bottom, Leading(left), turned),
            "right" => CssValues.Margin(top, Leading(right), bottom, left, turned),
            "top" => CssValues.Margin(Leading(top), right, bottom, left, turned),
            "bottom" => CssValues.Margin(top, right, Leading(bottom), left, turned),
            _ => CssValues.Margin(top, right, bottom, left, turned),
        };
    }

    /// <summary>
    /// The leading side of a child of an overlapping stack, which the spacing adds to: the logical property that holds it,
    /// the inline sides swapped on a child whose flow turns, since CSS maps them by its own direction where Avalonia lays
    /// the margin out in the stack's space (<see cref="MirroredFlows.Turned"/>), and the physical edge of its
    /// <c>Thickness</c> (the left one across, the top one down, the right and bottom ones in a reversed stack); none for a
    /// child of another panel.
    /// </summary>
    public static (string Name, string Edge)? Side(Control control) => control.GetVisualParent() switch
    {
        not StackPanel { Spacing: < 0 } => null,
        ReversibleStackPanel { ReverseOrder: true, Orientation: Orientation.Horizontal } => (MirroredFlows.Turned(control) ? "margin-inline-start" : "margin-inline-end", "right"),
        ReversibleStackPanel { ReverseOrder: true } => ("margin-block-end", "bottom"),
        StackPanel { Orientation: Orientation.Horizontal } => (MirroredFlows.Turned(control) ? "margin-inline-end" : "margin-inline-start", "left"),
        _ => ("margin-block-start", "top"),
    };

    /// <summary>The slot of a bound margin's leading side with the spacing added, for a child of an overlapping stack (<see cref="Leading(object, string)"/>).</summary>
    public static IEnumerable<InlineSlot> Slots(Control control) => Side(control) is { } side
        ? [new InlineSlot(side.Name, Layoutable.MarginProperty, Plans.ValueFormat.OverlapSide, string.Empty) { Argument = side.Edge }]
        : [];

    /// <summary>
    /// A bound margin's leading side with the spacing added, the plan's slot for a child of an overlapping stack whose
    /// margin the model gives (LAYOUT-304): its inline margin outranks the overlap rule, so the side is written after it.
    /// </summary>
    public static string Leading(object? value, string? edge) => value is global::Avalonia.Thickness thickness
        ? Leading(CssValues.Px(edge switch { "right" => thickness.Right, "top" => thickness.Top, "bottom" => thickness.Bottom, _ => thickness.Left }))
        : Leading("0px");

    private static string Leading(string length) => length == "auto" ? length : $"calc({length} + var(--so,0px))";
}

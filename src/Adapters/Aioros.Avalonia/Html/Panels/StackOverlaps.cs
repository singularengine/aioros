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
/// pass the margin to the element they hold.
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
        sheet.AddRule(name, $":where(.{name}>*,.{name}>{Contents}>*,.{name}>{Contents}>{Contents}>*){{--so:0px}}:where(.{name}>*+*,.{name}>*+{Contents}>*,.{name}>*+{Contents}>{Contents}>*){{--so:{length};{side}:{length}}}\n");
        return name;
    }

    /// <summary>
    /// A control's margin from its sides as CSS lengths (<see cref="CssValues.Margin(string, string, string, string)"/>), its
    /// leading side adding the spacing of the overlapping stack it is a child of, which is zero for the stack's first child.
    /// </summary>
    public static string Margin(Control control, string top, string right, string bottom, string left) =>
        (control.GetVisualParent() as StackPanel) switch
        {
            null or { Spacing: not < 0 } => CssValues.Margin(top, right, bottom, left),
            ReversibleStackPanel { ReverseOrder: true, Orientation: Orientation.Horizontal } => CssValues.Margin(top, Leading(right), bottom, left),
            ReversibleStackPanel { ReverseOrder: true } => CssValues.Margin(top, right, Leading(bottom), left),
            { Orientation: Orientation.Horizontal } => CssValues.Margin(top, right, bottom, Leading(left)),
            _ => CssValues.Margin(Leading(top), right, bottom, left),
        };

    private static string Leading(string length) => length == "auto" ? length : $"calc({length} + var(--so,0px))";
}

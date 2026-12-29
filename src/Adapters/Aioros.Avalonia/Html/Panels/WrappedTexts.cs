using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// A wrapping text in a box sized by its content (<c>data-aioros-shrink</c>): Avalonia's <c>TextBlock</c> desires the width
/// of its widest line once it wraps (<c>TextBlock.MeasureOverride</c> returns the text layout's <c>WidthIncludingTrailingWhitespace</c>),
/// so a card holding it shrinks to that line, where CSS cannot shrink a box of wrapped text below the room it wrapped in;
/// the fit module narrows the text to its widest line in the browser, and lets it stretch again to the room its box takes
/// from the rest of its content (LAYOUT-235). A text whose width or whose boxes' widths up to a fixed width are given by
/// their slots is left alone.
/// </summary>
internal static class WrappedTexts
{
    public const string Attribute = " data-aioros-shrink";

    public static string Mark(TextBlock text) =>
        text.TextWrapping != TextWrapping.NoWrap && ContentSized(text) ? Attribute : string.Empty;

    /// <summary>
    /// A wrap panel, or the box of a list laid out by one, in a box sized by its content (<c>data-aioros-shrink="items"</c>):
    /// Avalonia's <c>WrapPanel</c> desires the width of its widest line (<c>WrapPanel.MeasureOverride</c> returns the
    /// longest line's length), so a left-aligned stack holding a list of chips is as wide as the chips' lines, where CSS
    /// gives the wrapped box the room it wrapped in; the fit module narrows it to its widest line of items as it narrows
    /// a wrapped text (LAYOUT-244). A panel that stretches or justifies its items takes the whole width, as Avalonia's does.
    /// </summary>
    public static string Items(Control box, Panel? panel) =>
        panel is WrapPanel { Orientation: Orientation.Horizontal, ItemsAlignment: WrapPanelItemsAlignment.Start or WrapPanelItemsAlignment.Center or WrapPanelItemsAlignment.End } && double.IsNaN(panel.Width) && ContentSized(box)
            ? " data-aioros-shrink=\"items\""
            : string.Empty;

    private static bool ContentSized(Control text)
    {
        foreach (var control in text.GetSelfAndVisualAncestors().TakeWhile(static visual => visual is not TopLevel).OfType<Control>())
        {
            if (!double.IsNaN(control.Width))
            {
                return false;
            }

            if (Shrinks(control))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Shrinks(Control control) =>
        control.HorizontalAlignment != HorizontalAlignment.Stretch
        || control.GetVisualParent() switch
        {
            StackPanel { Orientation: Orientation.Horizontal } or WrapPanel or Canvas => true,
            Grid grid => Grid.GetColumnSpan(control) == 1 && grid.ColumnDefinitions.Count > Grid.GetColumn(control) && grid.ColumnDefinitions[Grid.GetColumn(control)].Width.IsAuto,
            DockPanel dock => DockPanel.GetDock(control) is Dock.Left or Dock.Right && !(dock.LastChildFill && ReferenceEquals(dock.Children.LastOrDefault(), control)),
            _ => false,
        };
}

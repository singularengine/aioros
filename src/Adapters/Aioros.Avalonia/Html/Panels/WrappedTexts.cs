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
internal static partial class WrappedTexts
{
    public const string Attribute = " data-aioros-shrink";

    /// <summary>The mark of a wrap panel's items, which the fit module narrows to their widest line.</summary>
    public const string ItemsAttribute = Attribute + "=\"items\"";

    /// <summary>
    /// The mark of a wrapping text in a box sized by its content; also when a container query around it sizes its box by
    /// its content in another state only, as the fit module lets a text stretch again to the room its box takes, so the
    /// mark changes nothing where the box stretches.
    /// </summary>
    public static string Mark(HtmlContext context, TextBlock text) =>
        text.TextWrapping != TextWrapping.NoWrap && (ContentSized(text) || Elsewhere(context, text, Attribute)) ? Attribute : string.Empty;

    /// <summary>
    /// A wrap panel, or the box of a list laid out by one, in a box sized by its content (<c>data-aioros-shrink="items"</c>):
    /// Avalonia's <c>WrapPanel</c> desires the width of its widest line (<c>WrapPanel.MeasureOverride</c> returns the
    /// longest line's length), so a left-aligned stack holding a list of chips is as wide as the chips' lines, where CSS
    /// gives the wrapped box the room it wrapped in; the fit module narrows it to its widest line of items as it narrows
    /// a wrapped text (LAYOUT-244). A panel that stretches or justifies its items takes the whole width, as Avalonia's does.
    /// </summary>
    public static string Items(HtmlContext context, Control box, Panel? panel) =>
        panel is WrapPanel { Orientation: Orientation.Horizontal, ItemsAlignment: WrapPanelItemsAlignment.Start or WrapPanelItemsAlignment.Center or WrapPanelItemsAlignment.End } && double.IsNaN(panel.Width) && (ContentSized(box) || Elsewhere(context, box, ItemsAttribute))
            ? ItemsAttribute
            : string.Empty;

    /// <summary>Whether a container query around the control gives it a mark in another state (<see cref="Unmarked"/>).</summary>
    private static bool Elsewhere(HtmlContext context, Control control, string attribute) =>
        context.Flags.Framed && context.Flags.Outputs.Elsewhere(control, text => Marks().Matches(text).Any(match => match.Value == attribute));

    /// <summary>
    /// The text a control writes without its marks: they are written in every state of the queries around it once one
    /// state gives them, so the comparison of those states leaves them out.
    /// </summary>
    public static string Unmarked(string text) => Marks().Replace(text, string.Empty);

    [System.Text.RegularExpressions.GeneratedRegex(" data-aioros-shrink(?:=\"items\")?(?=[ >])")]
    private static partial System.Text.RegularExpressions.Regex Marks();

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

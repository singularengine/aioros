using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>The text of a button-like control that Avalonia keeps on one line.</summary>
internal static class OneLineTexts
{
    /// <summary>
    /// Keeps a button's text on one line, clipped by its box, when its content is a value its presenter shows as a text
    /// that does not wrap: Avalonia's <c>ContentPresenter</c> builds a <c>TextBlock</c> for it (<c>CreateChild</c>, with
    /// the presenter's <c>TextWrapping</c>, <c>NoWrap</c> unless a theme sets it, as Fluent's check box does), and a
    /// button narrower than its text clips it (Trestle's "Seat here" in a narrow card, Rota's "Pass it on"). The text is
    /// clipped at the control's content box, not its padding: a <c>TextBlock</c> clips to its own bounds by default
    /// (<c>ClipToBoundsProperty.OverrideDefaultValue&lt;TextBlock&gt;(true)</c>) and its presenter arranges it inside its
    /// padding, so a text wider than a fixed-width button is cut where the padding starts (BUTTONS-344); CSS clips a box's
    /// children at its padding edge unless <c>overflow-clip-margin</c> says <c>content-box</c>, which applies to
    /// <c>overflow:clip</c>.
    /// </summary>
    public static string Of(ContentControl? control) =>
        Writes(control) ? "white-space:pre;overflow:clip;overflow-clip-margin:content-box;" : string.Empty;

    /// <summary>Whether the control's content is a value its presenter shows as a text on one line, or none, which a bound value may fill.</summary>
    public static bool Writes(ContentControl? control) =>
        control is { Content: not Control, ContentTemplate: null } && ItemLooks.Part<ContentPresenter>(control, "PART_ContentPresenter") is { TextWrapping: TextWrapping.NoWrap, Child: null or TextBlock };

    /// <summary>
    /// Whether a presenter shows its content as a text on one line: a value that is not a control, with no template, in a
    /// presenter whose <c>TextWrapping</c> its text block inherits, <c>NoWrap</c> unless a theme sets it; a missing
    /// presenter is Avalonia's default, which does not wrap.
    /// </summary>
    public static bool Shows(ContentPresenter? presenter, object? content) =>
        content is not Control && presenter is null or { Content: not Control, ContentTemplate: null, TextWrapping: TextWrapping.NoWrap, Child: null or TextBlock };

    /// <summary>
    /// Writes a presenter's text with <paramref name="write"/> in an element that keeps it on one line and clips it at its
    /// own bounds, as the text block Avalonia builds for it does: it takes the text's width, no more than its slot beside
    /// the control's other parts (a radio's mark, a tree row's chevron), where the web's anonymous text would wrap, and
    /// aligns its text as the presenter's <c>TextAlignment</c>, which the text block inherits, says; where the control's
    /// rows are measured in a scroll viewer at any width (a tree's items, <c>TreeView.xaml</c>'s <c>ScrollViewer</c>), its
    /// text takes its whole width, past the row, which the scroll viewer clips (<paramref name="unbounded"/>).
    /// </summary>
    public static void Write(HtmlContext context, ContentPresenter? presenter, object? content, Action write, bool unbounded = false)
    {
        if (!Shows(presenter, content))
        {
            write();
            return;
        }

        var aligned = presenter?.TextAlignment switch
        {
            TextAlignment.Center => " style=\"text-align:center\"",
            TextAlignment.Right => " style=\"text-align:right\"",
            TextAlignment.End => " style=\"text-align:end\"",
            _ => string.Empty,
        };
        context.Plan.Literal($"<span class=\"{(unbounded ? Unbounded(context) : Class(context))}\"{aligned}>");
        write();
        context.Plan.Literal("</span>");
    }

    /// <summary>The class of an element that keeps its text on one line, clipped at its own bounds (<see cref="Write"/>).</summary>
    public static string Class(HtmlContext context)
    {
        context.Sheet.AddRule("olt", ".olt{white-space:pre;overflow:clip;min-width:0;max-width:100%;text-align:start;outline:none}\n");
        return "olt";
    }

    private static string Unbounded(HtmlContext context)
    {
        context.Sheet.AddRule("olu", ".olu{white-space:pre;text-align:start}\n");
        return "olu";
    }
}

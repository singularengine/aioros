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
}

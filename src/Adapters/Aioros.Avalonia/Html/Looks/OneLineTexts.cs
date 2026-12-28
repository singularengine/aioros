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
    /// button narrower than its text clips it (Trestle's "Seat here" in a narrow card, Rota's "Pass it on").
    /// </summary>
    public static string Of(ContentControl? control) =>
        control is { Content: not null and not Control, ContentTemplate: null } && ItemLooks.Part<ContentPresenter>(control, "PART_ContentPresenter") is { Child: TextBlock { TextWrapping: TextWrapping.NoWrap } }
            ? "white-space:pre;"
            : string.Empty;
}

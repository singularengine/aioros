using System.Text;
using Aioros.Avalonia.Html.Looks;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Diagnostics;

namespace Aioros.Avalonia.Html.Templating;

/// <summary>
/// A text content a presenter shows through the text block Avalonia builds for it (TEXT-230): a foreground an app's style
/// gives that text block outranks the one it inherits from its control, so the text is written in a span of that colour,
/// where the web would let the inherited colour through.
/// </summary>
internal static class StyledTexts
{
    /// <summary>Writes the presenter's text with <paramref name="write"/>, inside a span of its text block's styled foreground when it has one.</summary>
    public static void Write(HtmlContext context, ContentPresenter? presenter, Action write)
    {
        if (presenter is null or { Content: Control } || presenter.Child is not TextBlock text
            || text.GetDiagnostic(TextElement.ForegroundProperty).Priority is not (BindingPriority.Style or BindingPriority.StyleTrigger)
            || CssValues.Brush(text.Foreground) is not { } color)
        {
            write();
            return;
        }

        context.Plan.Literal($"<span class=\"{context.Sheet.Class(null, new StringBuilder($"color:{color};"))}\">");
        write();
        context.Plan.Literal("</span>");
    }
}

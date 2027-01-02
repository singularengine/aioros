using Aioros.Markup;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html;

/// <summary>
/// The marks of a region holding answers and of a button waiting for one (<c>a:Web.Answers</c>, <c>a:Web.NeedsAnswer</c>), and of a region
/// answering keys and its buttons' keys (<c>a:Web.KeyScope</c>, <c>a:Web.Keys</c>), which a wrapper carrying one keeps on an element of its own.
/// </summary>
internal static class AnswerMarks
{
    public static string Of(Control control) =>
        (Web.GetAnswers(control) ? " data-aioros-answers" : string.Empty) + (Web.GetNeedsAnswer(control) ? " data-aioros-needs-answer" : string.Empty)
        + (Web.GetKeyScope(control) ? " data-aioros-keyscope" : string.Empty) + Writers.HotKeys.Scoped(Web.GetKeys(control));

    /// <summary>Whether the control carries any of them, so a wrapper is not written in its only child's place (<see cref="ContainerWriter.PassThrough"/>).</summary>
    public static bool Any(Control control) => Of(control).Length > 0;
}

using Aioros.Markup;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// The ids of the controls a <c>Label</c> targets (<c>Label.Target</c>) that the page does not name itself
/// (<c>a:Web.Id</c>), and of the labels themselves, given before the page is written so a label names its target wherever
/// the target sits, before the label or after it, and the target is named by its label (<c>aria-labelledby</c>).
/// </summary>
internal static class LabelTargets
{
    /// <summary>Names the targets of the labels under <paramref name="root"/> that have no id of their own.</summary>
    public static void Name(LabelIds ids, Control root)
    {
        var (index, labels) = (0, 0);
        foreach (var label in root.GetSelfAndVisualDescendants().OfType<Label>())
        {
            if (label.Target is not Control target)
            {
                continue;
            }

            if (Web.GetId(target) is null && ids.Of(target) is null)
            {
                ids.Name(target, $"label-target-{index++}");
            }

            ids.Label(label, target, Web.GetId(label) ?? $"label-of-{labels++}");
        }
    }
}

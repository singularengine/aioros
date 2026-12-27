using Avalonia;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// Keeps a written <c>ItemsRepeater</c> anchored at its first item when its items are replaced: the writer asks the
/// repeater for the elements of the items it writes, the first last (<see cref="RepeaterWriters"/>), and each element
/// asked for becomes the anchor its next measure starts from (<c>ViewportManager.OnMakeAnchor</c>), which only a rendered
/// frame lets go. A post that replaces the items recycles that element, and the next measure, finding no anchor in the
/// items, estimates one from a viewport the server's window never scrolled, from which a <c>UniformGridLayout</c> reflows
/// and throws (Meeple's players filter). The repeater is anchored again at the first of the new items, as the page a
/// post answers is shown from its top (ENGINE-888).
/// </summary>
internal static class RepeaterAnchors
{
    /// <summary>Anchors written repeaters again as their items are replaced, on Avalonia's thread once the web engine is set up.</summary>
    public static void Register() =>
        ItemsRepeater.ItemsSourceProperty.Changed.AddClassHandler<ItemsRepeater>(static (repeater, _) =>
        {
            if (repeater.Children.Count > 0 && repeater.ItemsSourceView is { Count: > 0 })
            {
                repeater.GetOrCreateElement(0);
            }
        });
}

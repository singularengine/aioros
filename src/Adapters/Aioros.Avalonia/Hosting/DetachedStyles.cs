using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.LogicalTree;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Takes the styles off a control a torn-down page drew without holding it in its logical tree (a <c>Viewbox</c>'s
/// container). Avalonia styles such a control when it is measured and takes a logical control's styles off when it leaves
/// the tree, but never this one's: its selectors keep listening to the classes of the ancestors it was measured under, so a
/// layout that outlives the page would keep the whole page alive.
/// </summary>
internal static class DetachedStyles
{
    public static void Remove(StyledElement element)
    {
        if (!((ILogical)element).IsAttachedToLogicalTree)
        {
            InvalidateStyles(element, recurse: false);
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "InvalidateStyles")]
    private static extern void InvalidateStyles(StyledElement element, bool recurse);
}

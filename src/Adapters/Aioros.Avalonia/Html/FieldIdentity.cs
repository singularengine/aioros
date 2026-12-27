using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html;

/// <summary>
/// A field's structural id: a hash of its control's place in its region (each ancestor's type, name and index among its
/// parent's children, up to the region's root), so a field keeps its name however many fields before it a render writes or
/// hides, as Blazor's sequence numbers come from the source and React's <c>useId</c> from the tree path, never from the
/// order of execution. Ids fall in <c>[2^30, 2^31)</c>, apart from the ids numbered in write order.
/// </summary>
internal static class FieldIdentity
{
    private const uint Offset = 2166136261;
    private const uint Prime = 16777619;

    /// <summary>The control's structural id, or none inside a bound list's or repeater's item, a data grid's row or a calendar, whose fields the plan numbers as it writes them.</summary>
    public static int? Of(Control control, Control? root) => Generated(control, root) ? null : Hash(control, root);

    private static bool Generated(Control control, Control? root)
    {
        for (var ancestor = Parent(control).Parent; ancestor is not null and not TopLevel && !ReferenceEquals(ancestor, root); ancestor = Parent(ancestor).Parent)
        {
            if (ancestor is ItemsControl { ItemsSource: not null } or ItemsRepeater { ItemsSource: not null } or DataGrid { ItemsSource: not null } or Calendar or CalendarItem)
            {
                return true;
            }
        }

        return false;
    }

    private static int Hash(Control control, Control? root)
    {
        var hash = Offset;
        Visual? current = control;
        while (current is not null and not TopLevel)
        {
            hash = Mix(hash, current.GetType().FullName);
            hash = Mix(hash, (current as StyledElement)?.Name);
            if (ReferenceEquals(current, root))
            {
                break;
            }

            var (parent, index) = Parent(current);
            hash = Mix(hash, index);
            current = parent;
        }

        return (int)((hash & (ListItemPosts.Structural - 1)) | ListItemPosts.Structural);
    }

    /// <summary>
    /// The element's parent, its logical one when it holds it among its children and its visual one otherwise, and its index
    /// there; a transitioning content control's content is its one content whichever place the transition gives it among
    /// the contents it holds while it plays (NAVIGATION-127).
    /// </summary>
    private static (Visual? Parent, int Index) Parent(Visual current)
    {
        var parent = ((ILogical)current).LogicalParent as Visual;
        var index = parent is TransitioningContentControl ? 0 : parent is ILogical logical ? IndexOf(logical.LogicalChildren, current) : -1;
        if (index < 0)
        {
            parent = current.GetVisualParent();
            index = parent is null ? -1 : IndexOf(parent.GetVisualChildren(), current);
        }

        return (parent, index);
    }

    private static int IndexOf(IEnumerable<object> children, object child)
    {
        var index = 0;
        foreach (var each in children)
        {
            if (ReferenceEquals(each, child))
            {
                return index;
            }

            index++;
        }

        return -1;
    }

    private static uint Mix(uint hash, string? text)
    {
        foreach (var character in text ?? string.Empty)
        {
            hash = (hash ^ character) * Prime;
        }

        return (hash ^ 0xFF) * Prime;
    }

    private static uint Mix(uint hash, int value)
    {
        for (var shift = 0; shift < 32; shift += 8)
        {
            hash = (hash ^ (uint)((value >> shift) & 0xFF)) * Prime;
        }

        return hash;
    }
}

using System.Diagnostics.CodeAnalysis;
using Aioros.Markup;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.LogicalTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// A window-filling layout whose <c>ScrollViewer</c> Avalonia gives the window's height: every parent from the window down
/// to it hands its children a bounded height (a split view, a dock panel's fill or side, a grid's star rows, a panel, a
/// border or a content control, a tab control's selected item, which Fluent's template fills the rest of the control with,
/// the item itself being its header in the strip and left out (LAYOUT-238), each child stretched without its own height), so the viewer scrolls its content while
/// the rest of the window stays, or a library's control that says it does (<c>a:Web.Layout="Dock"</c> for a panel,
/// <c>"Fill"</c> for a content control), or a layout's outlet. On the web the document takes the viewport's height and that chain fills it, so the
/// viewer is the scroll container instead of the document. A vertical <c>StackPanel</c> or another scroll viewer measures
/// with an infinite height and breaks the chain.
/// </summary>
internal static class ViewportShells
{
    public const string Fill = "vf";

    public const string Scroll = "vs";

    public const string ScrollBoth = "vsx";

    public const string Overlay = "vo";

    /// <summary>
    /// The shell's rules; a viewer whose bar hides (<c>AllowAutoHide</c>, Fluent's default) draws no classic bar, which
    /// would take its width from the content where Avalonia's bar overlays it, but a thin thumb of its own: the sticky
    /// <c>::before</c> its scroll timeline moves down the viewer as it scrolls, shown while the pointer is over the viewer or
    /// drags it (the scroll module's <c>data-aioros-dragging</c>); a viewer that follows its end (<see cref="ScrollEnds"/>)
    /// keeps its <c>::before</c> as the spacer that holds its content at its top and draws the thumb as its <c>::after</c>,
    /// which its reversed column puts first, its timeline running from its end. A browser without scroll timelines keeps its own bar.
    /// </summary>
    public const string Css = "form:has(.vf){height:100dvh;min-height:0!important;overflow:hidden}\n.vf{min-height:0!important}\n.c>.vf{flex:1 1 0!important}\n.vs{overflow:hidden auto!important}\n.vsx{overflow:auto!important}\n"
        + "@property --vo{syntax:\"<number>\";inherits:true;initial-value:0}\n@property --vov{syntax:\"<number>\";inherits:true;initial-value:0}\n@keyframes avo{from{--vo:0;--vov:1}to{--vo:1;--vov:1}}\n"
        + "@supports (animation-timeline:scroll()){\n.vo{scrollbar-width:none;animation:avo linear both;animation-timeline:scroll(self block)}\n.vo::-webkit-scrollbar{display:none}\n"
        + ".vo:not(.ff)::before,.vo.ff::after{content:\"\";position:sticky;top:calc(var(--vo)*(100% - 44px) + 2px);display:block;flex:none;align-self:flex-end;box-sizing:border-box;width:6px;height:40px;margin:0 2px -40px auto;border-radius:3px;background:color-mix(in srgb,currentColor 45%,transparent);opacity:0;transition:opacity .2s;z-index:1;pointer-events:none}\n"
        + ".vo.ff::after{top:calc((1 - var(--vo))*(100% - 44px) + 2px)}\n"
        + ".vo:is(:hover,[data-aioros-dragging]):not(.ff)::before,.vo.ff:is(:hover,[data-aioros-dragging])::after{opacity:var(--vov)}\n}\n";

    /// <summary>The role of each control of the tree that holds <paramref name="control"/>: a filling element or a scroll container.</summary>
    public static Dictionary<Control, string> Roles(Control control)
    {
        var root = control;
        while (root.Parent is Control parent and not TopLevel)
        {
            root = parent;
        }

        var roles = new Dictionary<Control, string>();
        _ = Mark(roles, root, null);
        return roles;
    }

    /// <summary>
    /// The role of a control in an unselected tab's content, which the tab control's writer builds in a hidden presenter
    /// after the shell's roles were read: the tab fills the window when it is selected as the selected one does, so its
    /// chain is read up to that presenter, then from the tab control up, once per presenter (LAYOUT-238).
    /// </summary>
    public static bool Hosted(Dictionary<Control, string> roles, Control control, [NotNullWhen(true)] out string? role)
    {
        role = null;
        for (var at = control; at.Parent is Control parent; at = parent)
        {
            if (parent is ContentPresenter { IsVisible: false, Parent: Panel panel } hosted
                && panel.Children.OfType<ContentPresenter>().FirstOrDefault(static host => host.Name == "PART_SelectedContentHost")?.TemplatedParent is TabControl tabs)
            {
                if (roles.TryAdd(hosted, string.Empty) && tabs.VerticalContentAlignment == VerticalAlignment.Stretch && Chain(tabs, null) is { } up && Mark(roles, hosted, hosted))
                {
                    roles.TryAdd(tabs, Fill);
                    up.ForEach(element => roles.TryAdd(element, Fill));
                }

                return roles.TryGetValue(control, out role) && role.Length > 0;
            }
        }

        return false;
    }

    private static bool Mark(Dictionary<Control, string> roles, Control root, Control? top)
    {
        var marked = false;
        foreach (var scroll in root.GetLogicalDescendants().Prepend(root).OfType<ScrollViewer>())
        {
            if (scroll.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled)
            {
                continue;
            }

            var scrolls = ScrollFrames.Scrolls(scroll.HorizontalScrollBarVisibility) ? ScrollBoth : Scroll;
            if (Chain(scroll, top) is { } chain)
            {
                roles[scroll] = Fill + " " + scrolls + (scroll.AllowAutoHide && scroll.VerticalScrollBarVisibility != ScrollBarVisibility.Hidden ? " " + Overlay : string.Empty);
                chain.ForEach(element => roles.TryAdd(element, Fill));
                marked = true;
            }
        }

        foreach (var panel in root.GetLogicalDescendants().Prepend(root).OfType<RelativePanel>())
        {
            if (Chain(panel, top, sides: true) is { } chain)
            {
                roles.TryAdd(panel, Fill);
                chain.ForEach(element => roles.TryAdd(element, Fill));
                marked = true;
            }
        }

        return marked;
    }

    /// <summary>
    /// The docked child of a dock panel that takes all the room left to it on one axis, or -1: Avalonia's <c>DockPanel</c>
    /// measures each docked child with the room the earlier ones left (<c>DockPanel.MeasureOverride</c>), and a
    /// <c>RelativePanel</c> that stretches with no size of its own desires all the room it is given
    /// (<c>RelativePanel.MeasureOverride</c>, <c>GetBoundingSize</c>), so a docked child holding one takes the rest and leaves
    /// none to the children after it (LAYOUT-246). Down, the panel itself is given a bounded height only on a chain from the window.
    /// </summary>
    public static int Claimant(Panel dock, bool down)
    {
        if (down && Chain(dock, null, sides: true) is null)
        {
            return -1;
        }

        for (var index = 0; index < dock.Children.Count; index++)
        {
            var child = dock.Children[index];
            var side = DockPanel.GetDock(child);
            if ((dock as DockPanel)?.LastChildFill != false && index == dock.Children.Count - 1)
            {
                break;
            }

            if ((side is Dock.Top or Dock.Bottom) == down
                && child.GetLogicalDescendants().Prepend(child).OfType<RelativePanel>().Any(panel => down ? Chain(panel, dock, sides: true) is not null : Across(panel, dock)))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Whether a relative panel stretches across with no width of its own up to <paramref name="top"/>, every parent between handing its children the room it has.</summary>
    private static bool Across(Control start, Control top)
    {
        for (var child = start; ; )
        {
            if (!child.IsVisible || child.HorizontalAlignment != HorizontalAlignment.Stretch || !double.IsNaN(child.Width) || !double.IsPositiveInfinity(child.MaxWidth))
            {
                return false;
            }

            switch (child.Parent)
            {
                case Control parent when ReferenceEquals(parent, top):
                    return true;
                case Control parent when parent is DockPanel or StackPanel { Orientation: Orientation.Vertical } or Decorator or ContentControl and not ScrollViewer:
                    child = parent;
                    break;
                case Grid grid when grid.ColumnDefinitions.Count == 0 || !grid.ColumnDefinitions[Math.Clamp(Grid.GetColumn(child), 0, grid.ColumnDefinitions.Count - 1)].Width.IsAuto:
                    child = grid;
                    break;
                case Panel panel when panel.GetType() == typeof(Panel):
                    child = panel;
                    break;
                default:
                    return false;
            }
        }
    }

    private static List<Control>? Chain(Control start, Control? top, bool sides = false)
    {
        var chain = new List<Control>();
        for (var child = start; ; )
        {
            if (!Stretched(child))
            {
                return null;
            }

            switch (child.Parent)
            {
                case null or TopLevel:
                    return chain;
                case Control parent when ReferenceEquals(parent, top):
                    return chain;
                case TabItem item when Passes(item, child):
                    child = item;
                    break;
                case Control parent when Passes(parent, child) || (sides && parent is Panel docked && DockAreas.Docks(docked)):
                    chain.Add(parent);
                    child = parent;
                    break;
                default:
                    return null;
            }
        }
    }

    /// <summary>
    /// The overflow of a scroll viewer outside a window-filling chain that Avalonia gives a finite height, read as it is
    /// written, so a height a container query gives an ancestor (a detail card's <c>MaxHeight</c> on a narrow page) is
    /// written under that query with the rest of the viewer's look (LAYOUT-234); nothing for a viewer that does not scroll down.
    /// </summary>
    public static string Overflow(ScrollViewer scroll) =>
        scroll.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled && Bounded(scroll)
            ? ScrollFrames.Scrolls(scroll.HorizontalScrollBarVisibility) ? "overflow:auto;" : "overflow:hidden auto;"
            : string.Empty;

    /// <summary>
    /// Whether Avalonia gives a scroll viewer outside a window-filling chain a finite height: its own height or maximum, or
    /// that of an ancestor its stretched parents hand down (a dialog's preview box), before a vertical stack or another
    /// viewer measures it with an infinite one; such a viewer scrolls its content in its box where the web would let it spill.
    /// </summary>
    private static bool Bounded(ScrollViewer scroll)
    {
        for (Control child = scroll; ; )
        {
            if (!double.IsNaN(child.Height) || !double.IsPositiveInfinity(child.MaxHeight))
            {
                return true;
            }

            if (child.VerticalAlignment != VerticalAlignment.Stretch || child.Parent is not Control parent || parent is TopLevel || parent is StackPanel { Orientation: Orientation.Vertical } or ScrollViewer { VerticalScrollBarVisibility: not ScrollBarVisibility.Disabled } or ItemsControl or Canvas or WrapPanel)
            {
                return false;
            }

            child = parent;
        }
    }

    private static bool Stretched(Control control) =>
        control.IsVisible && control.VerticalAlignment == VerticalAlignment.Stretch && double.IsNaN(control.Height) && double.IsPositiveInfinity(control.MaxHeight);

    private static bool Passes(Control parent, Control child) => parent switch
    {
        SplitView or Controls.Outlet => true,
        DockPanel dock => (dock.LastChildFill && dock.Children.LastOrDefault() == child) || DockPanel.GetDock(child) is Dock.Left or Dock.Right,
        Panel library when DockAreas.Docks(library) => library.Children.LastOrDefault() == child || DockPanel.GetDock(child) is Dock.Left or Dock.Right,
        ContentControl library when Web.GetLayout(library) == "Fill" => true,
        Grid grid => grid.RowDefinitions.Count == 0 || grid.RowDefinitions
            .Skip(Math.Clamp(Grid.GetRow(child), 0, grid.RowDefinitions.Count - 1)).Take(Math.Max(1, Grid.GetRowSpan(child)))
            .All(row => row.Height.IsStar),
        TabControl tabs => tabs.VerticalContentAlignment == VerticalAlignment.Stretch,
        TabItem => true,
        ScrollViewer { VerticalScrollBarVisibility: ScrollBarVisibility.Disabled } => true,
        StackPanel or ScrollViewer or ItemsControl => false,
        Panel => parent.GetType() == typeof(Panel),
        Decorator or UserControl or TransitioningContentControl => true,
        ContentControl => parent.GetType() == typeof(ContentControl),
        _ => false,
    };
}

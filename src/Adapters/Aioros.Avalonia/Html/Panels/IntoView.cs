using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// An element the page's code brings into view (<c>BringIntoView</c>, a list's <c>ScrollIntoView</c>), which the browser
/// brings into view in its own viewport: the server's window is laid out at the engine's size, so the offset Avalonia's
/// scroll content presenter would compute there is not the browser's (Atrium's hall came out 320 px short, its last work
/// beyond the browser's end). On the web engine a request is handled where it is raised, before any presenter moves its
/// offset, when a scroll content presenter around the target would move (a request of a detached control moves nothing
/// on either), and the target's element is marked (<c>data-aioros-into-view</c>), which the scroll module brings into view
/// as Avalonia's <c>ScrollContentPresenter.BringDescendantIntoView</c> does: the least scroll that shows it, in the
/// nearest viewer that has to move, stopping there (LAYOUT-130). A list's scroll to its selected item
/// (<c>AutoScrollToSelectedItem</c>) is the list's own mark instead (LAYOUT-131).
/// </summary>
internal static class IntoView
{
    private static readonly AttachedProperty<bool> RequestedProperty =
        AvaloniaProperty.RegisterAttached<Control, Control, bool>("AiorosIntoView");

    /// <summary>Handles the requests to bring an element into view on Avalonia's thread once the web engine is set up.</summary>
    public static void Register() =>
        Control.RequestBringIntoViewEvent.AddClassHandler<Control>(static (control, request) =>
        {
            if (!ReferenceEquals(control, request.Source))
            {
                return;
            }

            if (request.TargetObject is not Control target || !target.GetVisualAncestors().OfType<ScrollContentPresenter>().Any())
            {
                return;
            }

            request.Handled = true;
            if (target.TemplatedParent is null && !Selected(target))
            {
                target.SetValue(RequestedProperty, true);
                TopLevel.GetTopLevel(target)?.SetValue(RequestedProperty, true);
            }
        });

    /// <summary>
    /// The mark of the target's element, or of its content's when it is a content presenter, which writes no element of
    /// its own (a list's item container); the plan writes it only outside a bound list, whose items change with each render.
    /// </summary>
    public static string Attribute(Control control, PlanRecorder plan)
    {
        if (!Marked(control))
        {
            return string.Empty;
        }

        if (plan.Planning && control.GetVisualAncestors().OfType<ItemsControl>().Any(static items => LocalBindings.IsBound(items, ItemsControl.ItemsSourceProperty)))
        {
            plan.Fail("the page's code brings an item of a bound list into view as it loads, which the plan cannot follow for each render's items");
        }

        return " data-aioros-into-view";
    }

    /// <summary>
    /// Whether the code of the page or of a control around the control brings an element into view (a site of kind
    /// <c>B</c>): its fields are the engine's to post, as a field whose change the page's code handles is, so the code
    /// runs on the page the engine writes, whatever it reacts to (a selection, the model's own change).
    /// </summary>
    public static bool Brings(Control control) =>
        Aioros.Runtime.Handlers.HandlerSites.All.Any(static site => site.Kind == Events.HandledEvents.IntoView)
        && control.GetSelfAndVisualAncestors().Any(static ancestor => Aioros.Runtime.Handlers.HandlerSites.All.Any(site => site.Kind == Events.HandledEvents.IntoView && site.Owner == ancestor.GetType()));

    /// <summary>
    /// Shows the window of a page whose code, or the code of a page or control it holds (a page inside its layout), brings an element into view before a post runs on it, as the desktop's window
    /// is shown: Avalonia brings nothing of a window that is not shown into view (<c>IsEffectivelyVisible</c>).
    /// </summary>
    public static void Show(Window window)
    {
        if (window.Content is Control page && Aioros.Runtime.Handlers.HandlerSites.All.Any(static site => site.Kind == Events.HandledEvents.IntoView)
            && page.GetSelfAndLogicalDescendants().Any(static part => Aioros.Runtime.Handlers.HandlerSites.All.Any(site => site.Kind == Events.HandledEvents.IntoView && site.Owner == part.GetType())))
        {
            Hosting.Realization.LayOut(window);
        }
    }

    /// <summary>
    /// Lays out the shown window of such a page once the post ran, so the requests Avalonia queued while the page's layout
    /// was not valid (<c>IBringIntoViewLayoutManager</c>) run and mark their targets.
    /// </summary>
    public static void Run(Window window)
    {
        if (window.IsVisible)
        {
            window.UpdateLayout();
        }
    }

    /// <summary>
    /// Runs a step of the writer that moves the focus to read a look (a slider's keyboard focus), which a scroll viewer
    /// answers by bringing the focused control into view (<c>BringIntoViewOnFocusChange</c>), leaving no request behind:
    /// the page's code asked for none, so the browser opens the page where the desktop does (LAYOUT-208).
    /// </summary>
    public static T Unrequested<T>(Control control, Func<T> step)
    {
        ArgumentNullException.ThrowIfNull(step);
        var top = TopLevel.GetTopLevel(control);
        var root = (Visual?)top ?? control;
        var marked = root.GetSelfAndVisualDescendants().Where(static part => part.GetValue(RequestedProperty)).ToHashSet();
        var requested = top?.GetValue(RequestedProperty) ?? false;
        try
        {
            return step();
        }
        finally
        {
            foreach (var part in root.GetSelfAndVisualDescendants().Where(part => part != top && !marked.Contains(part)))
            {
                part.ClearValue(RequestedProperty);
            }

            top?.SetValue(RequestedProperty, requested);
        }
    }

    private static bool Marked(Control control) =>
        control.GetValue(RequestedProperty) || (control.GetVisualParent() is ContentPresenter presenter && ReferenceEquals(presenter.Child, control) && presenter.GetValue(RequestedProperty));

    /// <summary>Whether the page's code brought an element of the window into view, which only the engine's answer marks: a post that did is the engine's to write.</summary>
    public static bool Requested(Window window) => window.GetValue(RequestedProperty);

    /// <summary>The mark of a list that scrolls its selected item into view, which the scroll module follows as the selection changes; its selection is the visitor's or the model's, so the mark does not depend on it.</summary>
    public static string AutoScroll(SelectingItemsControl list) => list.AutoScrollToSelectedItem ? " data-aioros-autoscroll" : string.Empty;

    private static bool Selected(Control target) =>
        ItemsControl.ItemsControlFromItemContainer(target) is SelectingItemsControl { AutoScrollToSelectedItem: true } list
        && list.SelectedIndex >= 0 && ReferenceEquals(list.ContainerFromIndex(list.SelectedIndex), target);
}

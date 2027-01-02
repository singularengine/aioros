using Aioros.Markup;
using System.Collections.Immutable;
using System.Text;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Panels;
using Aioros.Avalonia.Html.Templating;
using Aioros.Avalonia.Html.Writers;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html;

/// <summary>
/// Writes a control no writer claims as a box: a panel's layout as CSS grid or flex, a link or a semantic tag where its
/// web hints ask for one, its children inside, each item of a plain items panel as a list item; or, for a wrapper that
/// adds nothing to its only child, the child alone.
/// </summary>
internal sealed class ContainerWriter(HtmlContext context)
{
    private PlanRecorder Plan => context.Plan;

    /// <summary>Fails the plan for a panel it cannot write for each render, or warns about one whose places do not follow the browser's width.</summary>
    private void Judge(Control control, ParentKind kind)
    {
        if (kind == ParentKind.Arranged && ArrangedPanels.Unplanned((Panel)control) is { } unplanned)
        {
            Plan.Fail(unplanned);
        }
        else if (kind == ParentKind.Arranged && ArrangedPanels.Reflows((Panel)control) is { } reflows)
        {
            Plan.Warn(reflows);
        }

        if (Looks.EffectStyles.Unmapped(control) is { } unmapped)
        {
            Plan.Warn(SourcePositions.Of(control, []) is { } at ? $"{at}: {unmapped}" : unmapped);
        }
    }

    public void Write(Control control, ParentKind parent)
    {
        var style = context.Box(control, parent);
        var (classes, kind) = PanelLayouts.Of(control, style, context.Sheet);
        Judge(control, kind);

        classes = CssValues.Join(classes, PanelSurfaces.Surface(control, style, context.Sheet));
        classes = CssValues.Join(classes, EmptyBoxes.Of(control, context.Sheet));
        var isLink = LinkAddresses.Links(control);
        var tag = isLink ? "a" : SemanticTag(control);
        if (control is global::Avalonia.Controls.Primitives.TemplatedControl templated && StateStyles.StylesTemplate(templated))
        {
            StateStyles.RegisterTemplate(context, templated);
        }
        else
        {
            StateStyles.Register(context, control);
        }

        Plan.Literal($"<{tag}{AutomationSemantics.Attributes(context, control, tag)}");
        context.Attributes(control);
        Plan.Literal(SharedSizes.Attributes(control));
        Plan.Literal(WrappedTexts.Items(context, control, control as Panel));
        Plan.Literal(DockAreas.Shares(control));
        Plan.Literal(Roving(control));
        RangeGroups.Attributes(context, control);
        DragWriters.Open(context, control, IsItemsPanel(control, out var owner) ? owner : null);
        if (isLink)
        {
            LinkAddresses.Write(Plan, control);
        }

        Plan.Literal($" class=\"{context.Classes(control, classes, BoundStyles.Strip(style, [.. BoundStyles.Slots(control).Where(static slot => slot.Name == "border-color")]))}\"");
        context.DynamicStyle(control);
        Plan.Literal(IsItemsPanel(control, out _) && AutomationSemantics.Attributes(context, control, tag).Length == 0 ? " role=\"list\">" : ">");
        context.Flags.WriteField(control);
        var tracks = kind == ParentKind.Dock && control is Panel docked && DockAreas.Requeried(docked) ? docked : null;
        if (tracks is not null)
        {
            var inner = DockAreas.Tracks(tracks);
            var layout = new StringBuilder("grid-area:1/1;min-height:0;");
            DockAreas.Layout(tracks, layout);
            context.Flags.Visit(inner);
            Plan.Literal($"<div class=\"{context.Flags.Classes(inner, null, layout)}\">");
        }

        WriteChildren(control, kind);
        Plan.Literal(tracks is null ? string.Empty : "</div>");
        RangeGroups.Close(context, control);
        ChoiceLists.Write(context, control);
        DragWriters.Close(context, control);
        Plan.Literal($"</{tag}>");
    }

    /// <summary>
    /// The only child of a wrapper that adds no box, no web hint, no bound style and no class of its owner's to it, written in
    /// its place; or nothing. A wrapper that clips adds no element either where its child fills it: the child's element
    /// carries the clip (<see cref="Clipping.InPlace"/>). A minimum height is a box of its own (<see cref="Write"/> writes it): an empty items control
    /// held to <c>MinHeight</c> keeps that room, as Avalonia's <c>Layoutable.MeasureCore</c> clamps its desired size to it.
    /// A wrapper a container query gives a box in another state keeps its element in every state (LAYOUT-257).
    /// </summary>
    public Control? PassThrough(Control control, ParentKind parent)
    {
        if (!PanelSurfaces.IsWrapper(control) || control.MinHeight > 0 || HasWebHints(control) || context.PartClasses.ContainsKey(control) || context.Adorned.ContainsKey(control)
            || (context.Flags.Framed && context.Flags.Outputs.BoxedElsewhere(control)))
        {
            return null;
        }

        var children = control.GetVisualChildren().OfType<Control>().Take(2).ToList();
        if (children.Count != 1)
        {
            return null;
        }

        var clip = Clipping.Clips(control) ? Clipping.Box(control) : context.ClippedInPlace.Contains(control) ? Clipping.InPlace(control) : string.Empty;
        var box = context.Box(control, parent).ToString();
        var unclipped = clip.Length > 0 ? box.Replace(clip, string.Empty, StringComparison.Ordinal) : box;
        if (unclipped.Length > 0 && !(parent == ParentKind.Single && unclipped is BoxStyles.Fills or BoxStyles.Grows))
        {
            return null;
        }

        if (clip.Length == 0)
        {
            return children[0];
        }

        if (!Clipping.FillsWrapper(control, children[0]))
        {
            return null;
        }

        context.ClippedInPlace.Add(children[0]);
        return children[0];
    }

    private string SemanticTag(Control control) => WebTags.Container(control, context.Sheet) ?? AutomationSemantics.Landmark(control) ?? "div";

    private static bool IsItemsPanel(Control control, out ItemsControl? items)
    {
        items = control is Panel && control.GetVisualParent() is ItemsPresenter { TemplatedParent: ItemsControl owner } && owner.GetType() == typeof(ItemsControl) ? owner : null;
        return items is not null;
    }

    private void WriteItem(global::Avalonia.Visual item, ParentKind kind)
    {
        context.Sheet.AddRule("li", ".li{display:contents}\n");
        Plan.Literal("<div role=\"listitem\" class=\"li\">");
        context.Write(item, kind);
        Plan.Literal("</div>");
    }

    private void WriteChildren(Control control, ParentKind kind)
    {
        if (control is ScrollViewer scroll && ScrollFrames.Frame(scroll) is { } frame)
        {
            if (ScrollFrames.Content(frame) is { } content)
            {
                context.Write(content, kind);
            }

            return;
        }

        if (Plan.Planning && control is Panel panel && control.GetVisualParent() is ItemsPresenter { TemplatedParent: ItemsControl items } && ListPlans.Applies(Plan, items))
        {
            ListPlans.Write(Plan, items, panel, container => ItemBody(panel, container, kind), Listed, context.Flags);
            return;
        }

        var listed = IsItemsPanel(control, out _);
        var children = control is RelativePanel relative ? RelativePlacement.Ordered(relative).ConvertAll(static child => (global::Avalonia.Visual)child) : control.GetVisualChildren().ToList();
        var list = Plan.Planning ? null : ItemIdentity.OfPanel(Plan, control, children);
        if (list is not null)
        {
            WriteBoundItems(children, kind, listed, list);
            return;
        }

        foreach (var child in children)
        {
            WriteChild(child, kind, listed);
        }
    }

    private void WriteChild(global::Avalonia.Visual child, ParentKind kind, bool listed)
    {
        if (listed)
        {
            WriteItem(child, kind);
        }
        else
        {
            context.Write(child, kind);
        }
    }

    /// <summary>The engine's items of a bound list: each with its key, or its index in the keyed item around it, counted in the region's shape, and its travelling states.</summary>
    private void WriteBoundItems(List<global::Avalonia.Visual> children, ParentKind kind, bool listed, ListedPanel list)
    {
        var (outer, place) = (context.Fields.ItemKey, context.Fields.ItemPlace);
        var mark = context.Fields.EnterList();
        foreach (var child in children)
        {
            context.Fields.ItemPlace = list.Key is not null ? null : outer is not null && child is Control container && ItemIdentity.Index(container) is { } index ? ItemKeys.Placed(place, index) : place;
            context.EnterListItem(outer, list.Key, (child as Control)?.DataContext);
            WriteChild(child, kind, listed);
            if (child is Control written)
            {
                Forms.ControlStates.WriteItem(context, written);
            }
        }

        context.Fields.ItemPlace = place;
        context.EnterItem(outer);
        context.Fields.LeaveList(mark);
    }

    /// <summary>A container written as an item of the panel that holds it, whatever list that panel is in.</summary>
    private ImmutableArray<IPlanNode> Listed(Control container) =>
        container.GetVisualParent() is Panel panel ? ItemBody(panel, container, PanelLayouts.Of(panel, new StringBuilder(), context.Sheet).Kind) : ItemBody(new StackPanel(), container, ParentKind.Column);

    private ImmutableArray<IPlanNode> ItemBody(Panel panel, Control item, ParentKind kind)
    {
        Plan.Begin(item.DataContext);
        context.Fields.EnterPlannedItem();
        if (IsItemsPanel(panel, out _))
        {
            WriteItem(item, kind);
        }
        else
        {
            context.Write(item, kind);
        }

        Forms.ControlStates.WriteItem(context, item);
        context.Fields.LeavePlannedItem();
        return Plan.End();
    }

    /// <summary>
    /// Avalonia's keyboard XY navigation (<c>XYFocus.NavigationModes</c> with <c>Keyboard</c>) as the framework's roving
    /// focus, on the panel that turns it on: the arrows of the panel's orientation move the focus, stopping at the ends; every
    /// item stays a tab stop unless the panel takes one (<c>KeyboardNavigation.TabNavigation="Once"</c>).
    /// </summary>
    private static string Roving(Control control)
    {
        if (!XyKeys(control) || control.Parent is Control parent && XyKeys(parent))
        {
            return string.Empty;
        }

        var axis = control is StackPanel stack ? (stack.Orientation == Orientation.Horizontal ? "horizontal" : "vertical") : "both";
        return string.Concat(
            $" data-aioros-roving=\"{axis}\" data-aioros-roving-ends=\"off\"",
            KeyboardNavigation.GetTabNavigation(control) == KeyboardNavigationMode.Once ? string.Empty : " data-aioros-roving-tabs=\"keep\"");
    }

    private static bool XyKeys(Control control) => control.GetValue(XYFocus.NavigationModesProperty).HasFlag(XYFocusNavigationModes.Keyboard);

    private static bool HasWebHints(Control control) =>
        Roving(control).Length > 0 || Web.GetSlots(control) is not null || Web.GetSlotActive(control) is not null || Web.GetCurrent(control) is not null || LocalBindings.IsBound(control, Web.CurrentProperty) || Web.GetHref(control) is not null || LocalBindings.IsBound(control, Web.HrefProperty) || Web.GetId(control) is not null || Web.GetTag(control) is not null
        || Web.GetTransitionName(control) is not null || !double.IsNaN(Web.GetHideAbove(control)) || !double.IsNaN(Web.GetHideBelow(control))
        || LocalBindings.IsBound(control, Layoutable.HeightProperty) || LocalBindings.IsBound(control, Layoutable.WidthProperty) || BoundStyles.Any(control)
        || Marked(control);

    private static bool Marked(Control control) =>
        DragWriters.Marks(control) || AnswerMarks.Any(control) || AutomationSemantics.Any(control) || FilteredLists.Marks(control) || ChoiceLists.Marks(control) || RangeGroups.Marks(control);
}

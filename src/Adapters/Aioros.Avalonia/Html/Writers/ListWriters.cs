using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Templating;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

internal static class ListWriters
{
    public static void WriteListBox(HtmlContext context, ListBox list, ParentKind parent)
    {
        using var standIn = ItemParts.StandIn(context, list);
        var windowed = ItemParts.Virtualizes(list);
        var containers = ItemParts.Containers(list);
        var multiple = list.SelectionMode.HasFlag(SelectionMode.Multiple);
        var style = context.Box(list, parent);
        BoxStyles.Font(style, list.FontSize, list.FontWeight, list.Foreground);
        BoxStyles.Fill(style, list.Background, list.BorderBrush, list.BorderThickness, list.CornerRadius, list.Padding);
        var sized = SizedPanel(list.ItemsPanelRoot);
        style.Append(sized is null ? Flow(list.ItemsPanelRoot) : string.Empty);
        style.Append(Scrolls(list) ? "overflow-y:auto;" : string.Empty);
        context.Plan.Literal($"<div role=\"{(multiple ? "group" : "radiogroup")}\"{ItemParts.PostsChange(list)}{(sized is null ? ItemParts.Shrinks(context, list) : string.Empty)} class=\"{context.Classes(list, ListClass(context, list.ItemsPanelRoot, sized is not null), style)}\"{Panels.IntoView.AutoScroll(list)}>");
        if (sized is not null)
        {
            context.Plan.Literal($"<div class=\"{context.Sheet.Class(list.ItemsPanelRoot is global::Avalonia.Controls.Primitives.UniformGrid ? null : "c", sized.Append(Flow(list.ItemsPanelRoot)))}\">");
        }

        var item = containers.Count > 0 ? ItemClass(context, list, containers[0]) : string.Empty;
        var input = ItemParts.Input(context, multiple) + (list.IsEffectivelyEnabled ? string.Empty : " disabled");
        var markup = new ChoiceMarkup($"<label class=\"{item}\">", $"<label class=\"{item}\">", input, "</label>");
        var positions = PositionClasses(context, list, ref containers);
        SlotSpec? learned = null;
        var first = containers.Count > 0 ? containers[0] : null;
        WriteChoices(context, list, containers, markup, container =>
        {
            learned = ReferenceEquals(container, first) ? ItemParts.LearnDisabled(context, list, container) : learned;
            Named(context, container);
            var presenter = ItemParts.Presenter(container, "PART_ContentPresenter");
            AlignContent(context, container, presenter);
            ItemStates.Write(context, container, () => ItemParts.Content(context, presenter, ParentKind.Column, looked: true));
        }, [.. positions.Select(name => new ChoiceMarkup($"<label class=\"{name}\">", $"<label class=\"{name}\">", input, "</label>"))], windowed, () => learned);
        context.Plan.Literal(sized is null ? "</div>" : "</div></div>");
    }
    /// <summary>
    /// The list element's layout class: none for a uniform grid that lays its items out itself, a kept stack for a panel
    /// stacking them down (their height kept as a stack panel keeps its children's), the window a long list is realized in
    /// included, so a list that scrolls in the room it is given keeps its rows at their height; a kept row for a panel
    /// stacking them across, which keeps them at their width; a column otherwise.
    /// </summary>
    private static string? ListClass(HtmlContext context, Panel? panel, bool sized) => Panels.PanelLayouts.Overlapped(Layout(context, panel, sized), panel, context.Sheet);

    private static string? Layout(HtmlContext context, Panel? panel, bool sized) => sized ? "c"
        : panel is global::Avalonia.Controls.Primitives.UniformGrid ? null
        : panel is StackPanel { Orientation: Orientation.Vertical } or VirtualizingStackPanel { Orientation: Orientation.Vertical } or Panels.WindowedPanel { Orientation: Orientation.Vertical } ? Panels.PanelLayouts.KeepsRows(context.Sheet)
        : panel is StackPanel { Orientation: Orientation.Horizontal } or VirtualizingStackPanel { Orientation: Orientation.Horizontal } ? Panels.PanelLayouts.KeepsColumns(context.Sheet)
        : "c";

    /// <summary>
    /// The box of an items panel with a size of its own (<c>&lt;WrapPanel Width="292" /&gt;</c>), which Avalonia lays out at
    /// that size inside the list, centered across a stretched slot as a sized control is: the panel's own element inside
    /// the list's, its items flowing in it; none for a panel the list's box stands for (LAYOUT-133).
    /// </summary>
    private static StringBuilder? SizedPanel(Panel? panel)
    {
        if (panel is null || (double.IsNaN(panel.Width) && double.IsNaN(panel.Height)))
        {
            return null;
        }

        var style = new StringBuilder();
        style.Append(double.IsNaN(panel.Width) ? string.Empty : $"width:{CssValues.Px(panel.Width)};");
        style.Append(double.IsNaN(panel.Height) ? string.Empty : $"height:{CssValues.Px(panel.Height)};");
        style.Append(panel.HorizontalAlignment switch
        {
            HorizontalAlignment.Left => "align-self:flex-start;",
            HorizontalAlignment.Right => "align-self:flex-end;",
            HorizontalAlignment.Center => "align-self:center;",
            _ => double.IsNaN(panel.Width) ? string.Empty : "align-self:center;",
        });
        return style;
    }

    public static void WriteTabStrip(HtmlContext context, TabStrip strip, ParentKind parent)
    {
        var containers = ItemParts.Containers(strip);
        var style = context.Box(strip, parent);
        BoxStyles.Fill(style, strip.Background, strip.BorderBrush, strip.BorderThickness, strip.CornerRadius, strip.Padding);
        style.Append("flex-direction:row;flex-wrap:wrap;");
        context.Plan.Literal($"<div role=\"radiogroup\"{ItemParts.PostsChange(strip)} class=\"{context.Classes(strip, "c", style)}\">");
        var tab = containers.Count > 0 ? TabClass(context, containers[0]) : string.Empty;
        var markup = new ChoiceMarkup($"<label class=\"{tab}\">", $"<label class=\"{tab}\">", ItemParts.Input(context, multiple: false), "</label>");
        WriteChoices(context, strip, containers, markup, container => ItemParts.Content(context, ItemParts.Presenter(container, "PART_ContentPresenter"), ParentKind.Row, Looked(container)));
        context.Plan.Literal("</div>");
    }

    public static void WriteTabControl(HtmlContext context, TabControl tabs, ParentKind parent) => TabWriters.Write(context, tabs, parent);

    /// <summary>
    /// Whether the list scrolls its items as its template's <c>ScrollViewer</c> does, whatever gives it its height (a height
    /// of its own, the remaining height of a dock panel, a star row), unless its vertical scroll bar is disabled; a list
    /// whose height nothing limits grows with its items, as on the desktop.
    /// </summary>
    private static bool Scrolls(ListBox list) =>
        ScrollViewer.GetVerticalScrollBarVisibility(list) != global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;

    public static string Flow(Panel? panel) => panel switch
    {
        StackPanel { Orientation: Orientation.Horizontal } stack => $"flex-direction:row;gap:{CssValues.Px(Math.Max(0, stack.Spacing))};",
        StackPanel stack when stack.Spacing > 0 => $"gap:{CssValues.Px(stack.Spacing)};",
        WrapPanel wrap => $"flex-direction:row;flex-wrap:wrap;align-content:flex-start;column-gap:{CssValues.Px(wrap.ItemSpacing)};row-gap:{CssValues.Px(wrap.LineSpacing)};",
        global::Avalonia.Controls.Primitives.UniformGrid uniform => Uniform(uniform),
        _ => string.Empty,
    };

    /// <summary>A list whose items a uniform grid lays out: a grid of equal columns, and of equal rows as tall as its tallest item, as Avalonia's <c>UniformGrid</c> sizes its cells.</summary>
    private static string Uniform(global::Avalonia.Controls.Primitives.UniformGrid uniform)
    {
        var style = new StringBuilder();
        Panels.PanelSurfaces.LayoutUniform(uniform, style);
        return style.Append("grid-auto-rows:1fr;").ToString();
    }

    private static void WriteChoices(HtmlContext context, SelectingItemsControl list, IReadOnlyList<Control> containers, ChoiceMarkup markup, Action<Control> write, ImmutableArray<ChoiceMarkup> positions = default, bool windowed = false, Func<SlotSpec?>? learned = null)
    {
        context.Fields.Add(list);
        var (items, bodies) = ItemParts.Bodies(context, list, containers, write);
        var (selected, selection) = ItemParts.Selection(context, list, items is not null);
        var disabled = learned is null || !list.IsEffectivelyEnabled ? null : items is not null ? learned() : ItemParts.DisabledAt(containers);
        context.Plan.Add(ItemIdentity.Keyed(context.Plan, new ChoiceNode(items?.Getter, selected, markup, bodies)
        {
            ItemsSource = items?.Spec, Selection = selection, Field = Forms.FieldSpecs.Of(context.Plan, list), Fixed = context.Fields.FixedOf(list), Positions = positions.IsDefault ? [] : positions,
            Windowed = windowed && items is not null, Disabled = disabled, IsDisabled = disabled is null ? null : Slots.Predicate(disabled),
        }, list, containers));
        if (windowed && items is null && LocalBindings.IsBound(list, ItemsControl.ItemsSourceProperty))
        {
            context.Plan.Literal(ListWindows.Tail(list.ItemCount));
        }
    }

    /// <summary>
    /// The class of the item's label by position (first, middle, last, only) when a <c>:nth-child</c> style may give
    /// them different looks: from the list's containers, or from stand-in lists while a plan learns a bound list; empty
    /// when every position has the first item's class.
    /// </summary>
    private static ImmutableArray<string> PositionClasses(HtmlContext context, ListBox list, ref IReadOnlyList<Control> containers)
    {
        if (containers.Count == 0 || !Templating.ItemPositions.CountsChildren(list))
        {
            return [];
        }

        ImmutableArray<string> classes;
        if (context.Plan.Planning && LocalBindings.IsBound(list, ItemsControl.ItemsSourceProperty))
        {
            classes = Templating.ItemPositions.Containers(list, container => ItemClass(context, list, container));
            containers = ItemParts.Containers(list);
        }
        else
        {
            var all = containers;
            var at = (int index) => ItemClass(context, list, all[index]);
            classes = all.Count == 1 ? [at(0), at(0), at(0), at(0)] : [at(0), at(all.Count > 2 ? 1 : 0), at(all.Count - 1), at(0)];
        }

        return classes.IsEmpty || classes.Distinct(StringComparer.Ordinal).Count() == 1 ? [] : classes;
    }

    public static void WriteTabContent(HtmlContext context, TabControl tabs, TabItem item)
    {
        var host = ItemLooks.Part<ContentPresenter>(tabs, "PART_SelectedContentHost");
        if (item.IsSelected && host?.Child is { } selected)
        {
            context.Write(selected, ParentKind.Single);
            return;
        }

        if (host?.Parent is not Panel panel || item.Content is null)
        {
            return;
        }

        var hosted = new ContentPresenter { ContentTemplate = item.ContentTemplate ?? tabs.ContentTemplate, IsVisible = false };
        panel.Children.Add(hosted);
        context.Flags.Name(tabs, hosted, "t", tabs.IndexFromContainer(item));

        hosted.Content = item.Content;
        ThemeLooks.ExpandTemplates(hosted);
        LayOut(hosted, host);
        if (hosted.Child is { } child)
        {
            context.Write(child, ParentKind.Single);
        }

        if (item.Content is Control)
        {
            hosted.Content = null;
        }

        panel.Children.Remove(hosted);
    }

    /// <summary>
    /// Lays an unselected tab's content out in the room the selected content host has, as Avalonia's host lays out the
    /// content of whichever tab is selected, so what reads its arranged size (a shape filling its cell) is written at it.
    /// </summary>
    private static void LayOut(ContentPresenter hosted, ContentPresenter host)
    {
        var room = host.Bounds.Size;
        hosted.IsVisible = true;
        hosted.Measure(room);
        hosted.Arrange(new Rect(room));
        hosted.IsVisible = false;
    }

    /// <summary>Bounds every item's content its presenter centres or right-aligns, as Avalonia arranges each (BUTTONS-343, ITEMS-389).</summary>
    private static void AlignContent(HtmlContext context, Control container, ContentPresenter? presenter) =>
        context.Sheet.Align(container is ContentControl { HorizontalContentAlignment: HorizontalAlignment.Center or HorizontalAlignment.Right } ? presenter?.Child : null);

    public static bool Looked(Control container) => ItemLooks.Part<Border>(container, "PART_LayoutRoot") is not null;

    private static string ItemClass(HtmlContext context, ListBox list, Control container)
    {
        var style = new StringBuilder("position:relative;display:flex;flex-direction:column;cursor:pointer;");
        if (container is not ContentControl item)
        {
            return context.Sheet.Class(null, style);
        }

        var presenter = ItemParts.Presenter(container, "PART_ContentPresenter");
        style.Append(ItemBox(list, item, presenter));
        if (presenter is null)
        {
            return context.Sheet.Class(null, style.Append(Clip(item)));
        }

        var frame = Frame(item, presenter);
        Control part = frame is null ? presenter : frame;
        var border = ItemLooks.RestBorder(item, part);
        style.Append(border != default ? $"border-width:{BoxStyles.Edges(border)};border-style:solid;" : string.Empty);
        var corners = frame?.CornerRadius ?? presenter.CornerRadius;
        style.Append(corners != default ? $"border-radius:{BoxStyles.Corners(corners)};" : string.Empty);
        style.Append(frame is { Padding: var padding } && padding != default ? CssValues.Padding(padding + item.Padding) : string.Empty);
        style.Append(presenter.GetValue(TextBlock.LineHeightProperty) is var line and > 0 ? $"line-height:{CssValues.Px(line)};" : string.Empty);
        return context.Sheet.Class(ItemLooks.Class(context, item, part, presenter, ItemLooks.Checked), style.Append(Clip(item)));
    }

    /// <summary>The clip of an item, which clips to its bounds as every templated control does unless it says otherwise (<see cref="Clipping"/>, LAYOUT-190).</summary>
    private static string Clip(ContentControl item) => ItemLooks.Clip(item);

    /// <summary>
    /// The named border an item container theme draws around the content presenter as its template's root (a game tile's
    /// frame, ITEMS-161), whose look the item's label takes; null for Fluent's, whose presenter is the root.
    /// </summary>
    private static Border? Frame(ContentControl item, ContentPresenter presenter) =>
        item.GetVisualChildren().FirstOrDefault() is Border { Name.Length: > 0 } frame && frame.IsVisualAncestorOf(presenter) ? frame : null;

    /// <summary>The item container's box from its theme: padding, sizes, the font its content presenter gives the content where it differs from the list's, and where its content sits.</summary>
    private static string ItemBox(ListBox list, ContentControl item, ContentPresenter? presenter)
    {
        var (weight, size) = presenter is null ? (item.FontWeight, item.FontSize) : (presenter.FontWeight, presenter.FontSize);
        var style = new StringBuilder();
        var padding = ItemLooks.AtRest(item, () => item.Padding);
        style.Append(padding != default ? CssValues.Padding(padding) : string.Empty);
        style.Append(item.MinHeight > 0 ? $"min-height:{CssValues.Px(item.MinHeight)};" : string.Empty);
        style.Append(!double.IsNaN(item.Height) ? $"height:{CssValues.Px(item.Height)};" : string.Empty);
        style.Append(!double.IsNaN(item.Width) ? $"width:{CssValues.Px(item.Width)};" : string.Empty);
        style.Append(item.MinWidth > 0 ? $"min-width:{CssValues.Px(item.MinWidth)};" : string.Empty);
        style.Append(double.IsFinite(item.MaxWidth) ? $"max-width:{CssValues.Px(item.MaxWidth)};" : string.Empty);
        style.Append(item.Margin != default ? CssValues.Margin(item.Margin) : string.Empty);
        style.Append(weight != list.FontWeight ? $"font-weight:{(int)weight};" : string.Empty);
        style.Append(Math.Abs(size - list.FontSize) > 0.001 ? $"font-size:{CssValues.Px(size)};" : string.Empty);
        style.Append(item.VerticalContentAlignment switch
        {
            VerticalAlignment.Center => "justify-content:center;",
            VerticalAlignment.Bottom => "justify-content:flex-end;",
            _ => string.Empty,
        });
        style.Append(item.HorizontalContentAlignment switch
        {
            HorizontalAlignment.Center => "align-items:safe center;",
            HorizontalAlignment.Right => "align-items:safe flex-end;",
            _ => string.Empty,
        });
        return style.Append(ItemLooks.OneLine(item)).ToString();
    }

    /// <summary>An item's automation name as text only assistive technologies read, which names its input (an icon-only toggle group item).</summary>
    private static void Named(HtmlContext context, Control container)
    {
        if (global::Avalonia.Automation.AutomationProperties.GetName(container) is { Length: > 0 } name)
        {
            ToggleWriters.AddHidden(context);
            context.Plan.Literal($"<span class=\"vh\">{CssValues.Encode(name)}</span>");
        }
    }

    /// <summary>A tab's own size and minimum height, and the line height its header presenter sets.</summary>
    private static void Sizing(StringBuilder style, TemplatedControl item)
    {
        style.Append(item.MinHeight > 0 ? $"min-height:{CssValues.Px(item.MinHeight)};" : string.Empty);
        BoxStyles.Size(style, item);
        var line = ItemLooks.Part<ContentPresenter>(item, "PART_ContentPresenter")?.GetValue(TextBlock.LineHeightProperty) ?? double.NaN;
        style.Append(double.IsFinite(line) && line > 0 ? $"line-height:{CssValues.Px(line)};" : string.Empty);
    }

    public static string TabClass(HtmlContext context, Control container, string selected = ItemLooks.Checked)
    {
        var button = selected != ItemLooks.Checked;
        var style = new StringBuilder("position:relative;display:flex;flex-direction:row;align-items:center;cursor:pointer;white-space:nowrap;");
        if (container is not TemplatedControl item || ItemLooks.Part<Border>(container, "PART_LayoutRoot") is not { } root)
        {
            return context.Classes(container, null, style);
        }

        BoxStyles.Font(style, item.FontSize, item.FontWeight, null);
        var padding = item.Padding + (ItemLooks.Part<ContentPresenter>(item, "PART_ContentPresenter")?.Margin ?? default);
        style.Append(padding != default ? CssValues.Padding(padding) : button ? "padding:0;" : string.Empty);
        Sizing(style, item);
        style.Append(item.Margin != default ? CssValues.Margin(item.Margin) : string.Empty);
        style.Append(root.CornerRadius != default ? $"border-radius:{CssValues.Px(root.CornerRadius.TopLeft)};" : string.Empty);
        style.Append(root.BorderThickness != default ? $"border-width:{BoxStyles.Edges(root.BorderThickness)};border-style:solid;" : button ? "border-width:0;" : string.Empty);
        style.Append(!item.IsEffectivelyEnabled && item.Opacity < 1 ? $"opacity:{CssValues.Num(item.Opacity)};" : string.Empty);
        var look = ItemLooks.Class(context, item, root, root, selected);
        if (item is HeaderedContentControl { HorizontalContentAlignment: HorizontalAlignment.Stretch, Header: Control { HorizontalAlignment: HorizontalAlignment.Stretch } header } && double.IsNaN(header.Width))
        {
            context.Sheet.AddRule("tbs", $"{ItemLooks.Through(".tbs>:last-child")}{{flex:1 1 auto;min-width:0}}\n");
            look = CssValues.Join(look, "tbs");
        }

        var pipe = ItemLooks.Pipe(container);
        if (pipe.Length > 0)
        {
            var name = "tb" + CssValues.Hash(pipe);
            context.Sheet.AddRule(name, string.Create(CultureInfo.InvariantCulture, $".{name}::after{{content:\"\";position:absolute;display:none;{pipe}}}.{name}{selected}::after{{display:block}}\n"));
            look = CssValues.Join(look, name);
        }

        return context.Classes(container, look, style);
    }
}

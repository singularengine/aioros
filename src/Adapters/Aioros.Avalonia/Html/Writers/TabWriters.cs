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
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A tab control as the WAI-ARIA tabs pattern: a <c>role="tablist"</c> of <c>role="tab"</c> buttons (inside the box of
/// the strip its theme draws around its items presenter, as shadcn's <c>TabsList</c> in Aioros.Cosmo), the selected
/// one holding the hidden field that names its index, then one <c>role="tabpanel"</c> per tab, all but the selected one
/// <c>hidden</c>. The framework's keyboard module selects a tab on a click or with the keys, without a request. The list
/// takes its items panel's spacing as its gap and its items presenter's margin once, around it (NAVIGATION-153), and the panels take the content host's margin, whatever panel the template
/// lays them in, clipped where the panel holding the content host clips it (Fluent's <c>Panel ClipToBounds="True"</c>, so a
/// strip taller than the control leaves its content no room and shows none of it).
/// </summary>
internal static class TabWriters
{
    private const string SelectedLook = "[aria-selected=\"true\"]";

    /// <summary>The border around the tab control's items presenter that draws a strip, or null.</summary>
    public static Border? Strip(TabControl tabs) =>
        ItemLooks.Part<ItemsPresenter>(tabs, "PART_ItemsPresenter")?.GetVisualParent() is Border { } border
        && (border.Background is not null || border.BorderThickness != default)
            ? border
            : null;

    public static void Write(HtmlContext context, TabControl tabs, ParentKind parent)
    {
        using var standIn = ItemParts.StandIn(context, tabs);
        var containers = ItemParts.Containers(tabs);
        var strip = Strip(tabs);
        var style = context.Box(tabs, parent);
        BoxStyles.Font(style, tabs.FontSize, tabs.FontWeight, tabs.Foreground);
        var paddings = Paddings(tabs, strip);
        var root = Aligned(tabs);
        var inner = root is null ? style : new StringBuilder(Placement(root));
        BoxStyles.Fill(inner, tabs.Background, tabs.BorderBrush, tabs.BorderThickness, tabs.CornerRadius, paddings.Around);
        inner.Append(tabs.TabStripPlacement switch
        {
            Dock.Left => "flex-direction:row;",
            Dock.Right => "flex-direction:row-reverse;",
            Dock.Bottom => "flex-direction:column-reverse;",
            _ => "flex-direction:column;",
        });
        var spacing = strip?.GetVisualParent() is StackPanel stack ? stack.Spacing : 0;
        inner.Append(spacing > 0 ? $"gap:{CssValues.Px(spacing)};" : string.Empty);
        context.Sheet.AddRule("tph", "[role=tabpanel][hidden],[role=tab][hidden]{display:none!important}\n");
        context.Plan.Literal($"<div data-aioros-tabs class=\"{context.Classes(tabs, "c", style)}\">");
        context.Plan.Literal(root is null ? string.Empty : $"<div class=\"{context.Sheet.Class("c", inner)}\">");
        context.Fields.Add(tabs);
        var (items, headers) = ItemParts.Bodies(context, tabs, containers, container => WriteHeader(context, container));
        var (selected, selection) = ItemParts.Selection(context, tabs, items is not null);
        var choices = new TabChoices(items, headers, selected, selection);
        WriteList(context, tabs, strip, containers, choices, paddings.List);
        WritePanels(context, tabs, containers, choices, paddings.Panel);
        context.Plan.Literal(root is null ? "</div>" : "</div></div>");
    }

    /// <summary>
    /// The template's root border when it is not stretched, as Fluent's takes the tab control's own alignments
    /// (<c>HorizontalAlignment="{TemplateBinding HorizontalAlignment}"</c>): Avalonia arranges it at its desired size where
    /// they place it inside the control's box (<c>Layoutable.ArrangeCore</c>), so a control wider or taller than its tabs
    /// and content draws its fill only around them (ITEMS-402); null when it fills the box.
    /// </summary>
    private static Border? Aligned(TabControl tabs) =>
        tabs.GetVisualChildren().FirstOrDefault() is Border root && ReferenceEquals(root.TemplatedParent, tabs)
        && (root.HorizontalAlignment != HorizontalAlignment.Stretch || root.VerticalAlignment != VerticalAlignment.Stretch)
            ? root
            : null;

    private static string Placement(Border root) =>
        (root.HorizontalAlignment switch
        {
            HorizontalAlignment.Left => "align-self:flex-start;",
            HorizontalAlignment.Center => "align-self:center;",
            HorizontalAlignment.Right => "align-self:flex-end;",
            _ => string.Empty,
        }) + (root.VerticalAlignment switch
        {
            VerticalAlignment.Center => "margin-top:auto;margin-bottom:auto;",
            VerticalAlignment.Bottom => "margin-top:auto;",
            VerticalAlignment.Stretch => "flex:1 1 auto;",
            _ => string.Empty,
        }) + "max-width:100%;max-height:100%;";

    private static void WriteHeader(HtmlContext context, Control container) =>
        ItemStates.WriteTab(context, container, () => TabHeaders.Write(context, container));

    private static void WriteList(HtmlContext context, TabControl tabs, Border? strip, IReadOnlyList<Control> containers, TabChoices choices, Thickness padding)
    {
        var vertical = tabs.TabStripPlacement is Dock.Left or Dock.Right;
        var box = strip is null ? new StringBuilder() : context.Box(strip, ParentKind.Column);
        if (strip is not null)
        {
            BoxStyles.Fill(box, strip.Background, strip.BorderBrush, strip.BorderThickness, strip.CornerRadius, strip.Padding);
        }

        box.Append(strip is null && padding != default ? CssValues.Padding(padding) : string.Empty);
        var margin = strip is null ? ItemLooks.Part<ItemsPresenter>(tabs, "PART_ItemsPresenter")?.Margin ?? default : default;
        box.Append(margin != default ? CssValues.Margin(margin) : string.Empty);
        var (flow, uniform) = Flow(tabs, strip is null, vertical);
        box.Append(flow);
        box.Append(vertical ? "flex:none;max-width:100%;" : string.Empty);
        var orientation = vertical ? " aria-orientation=\"vertical\"" : string.Empty;
        context.Plan.Literal($"<div role=\"tablist\"{orientation}{ItemParts.PostsChange(tabs)} class=\"{context.Sheet.Class(uniform ? null : "c", box)}\">");
        var bounded = !vertical && ItemLooks.Part<ItemsPresenter>(tabs, "PART_ItemsPresenter")?.Panel is WrapPanel { Orientation: global::Avalonia.Layout.Orientation.Horizontal };
        var each = containers.Select(container => Tab(context, container, bounded)).ToImmutableArray();
        var markup = each.FirstOrDefault() ?? Tab("button type=\"button\"", null, string.Empty);
        WriteHeaders(context, tabs, containers, choices, (markup, each));
        context.Plan.Literal("</div>");
    }

    private static void WriteHeaders(HtmlContext context, TabControl tabs, IReadOnlyList<Control> containers, TabChoices choices, (ChoiceMarkup First, ImmutableArray<ChoiceMarkup> Each) markups) =>
        context.Plan.Add(ItemIdentity.Keyed(context.Plan, context.Fields.Fixing(tabs, new ChoiceNode(choices.Items?.Getter, choices.Selected, markups.First, choices.Headers)
        {
            ItemsSource = choices.Items?.Spec, Selection = choices.Selection, Field = Forms.FieldSpecs.Of(context.Plan, tabs), Each = choices.Items is null ? markups.Each : [],
        }), tabs, containers));

    private static void WritePanels(HtmlContext context, TabControl tabs, IReadOnlyList<Control> containers, TabChoices choices, Thickness padding)
    {
        var panel = new StringBuilder();
        var content = ItemLooks.Part<ContentPresenter>(tabs, "PART_SelectedContentHost");
        var host = content?.Margin ?? default;
        var margin = new Thickness(padding.Left + host.Left, padding.Top + host.Top, padding.Right + host.Right, padding.Bottom + host.Bottom);
        panel.Append(margin != default ? CssValues.Margin(margin) : string.Empty);
        panel.Append(tabs.TabStripPlacement is Dock.Left or Dock.Right ? "flex:1 1 auto;min-width:0;" : "flex:1 1 auto;min-height:0;");
        panel.Append(content?.GetVisualParent() is Panel { ClipToBounds: true } ? "overflow:clip;" : string.Empty);
        var name = content is null ? context.Sheet.Class("c", panel) : Hosted(context, content, panel);
        if (HidesEmpty(tabs))
        {
            var empty = "te" + CssValues.Hash(name);
            context.Sheet.AddRule(empty, $".{empty}:empty{{display:none}}\n");
            name = CssValues.Join(name, empty);
        }

        var (_, panels) = ItemParts.Bodies(context, tabs, containers, container => ListWriters.WriteTabContent(context, tabs, (TabItem)container));
        var markup = new ChoiceMarkup($"<div role=\"tabpanel\" hidden class=\"{name}\">", $"<div role=\"tabpanel\" class=\"{name}\">", null, "</div>");
        context.Plan.Add(ItemIdentity.Keyed(context.Plan, new ChoiceNode(choices.Items?.Getter, choices.Selected, markup, panels) { ItemsSource = choices.Items?.Spec, Selection = choices.Selection }, tabs, containers));
    }

    /// <summary>
    /// The class of the panels' look, kept as the content host's, so a container query's setter on the tab control's
    /// <c>Padding</c> or on the host's <c>Margin</c> is written under its <c>@container</c> as any control's look is
    /// (Quiver's narrow side tabs, NAVIGATION-152).
    /// </summary>
    private static string Hosted(HtmlContext context, ContentPresenter content, StringBuilder panel)
    {
        context.Flags.Visit(content);
        return context.Classes(content, "c", panel);
    }

    /// <summary>
    /// Whether the template's content host hides itself while the selected content is null (Aioros.Cosmo's tabs, whose
    /// strip alone is shadcn/ui's <c>TabsList</c>), read from the host or from its binding's converter given nothing: then a
    /// panel that holds nothing is out of the layout, as Avalonia's stack panel leaves out the hidden host and its spacing.
    /// </summary>
    private static bool HidesEmpty(TabControl tabs)
    {
        if (ItemLooks.Part<ContentPresenter>(tabs, "PART_SelectedContentHost") is not { } host)
        {
            return false;
        }

        if (tabs.SelectedContent is null)
        {
            return !host.IsVisible;
        }

        return global::Avalonia.Data.BindingOperations.GetBindingExpressionBase(host, Visual.IsVisibleProperty) is { } expression
            && TemplateBindings.Property(expression, tabs) == TabControl.SelectedContentProperty
            && TemplateConverters.Converter(expression) is { } converter
            && converter.Convert(null, typeof(bool), TemplateConverters.Parameter(expression), CultureInfo.InvariantCulture) is false;
    }

    /// <summary>How the strip lays out its tabs: as the template's uniform grid lays them out (equal columns), else in a row or a column, with the stack panel's spacing.</summary>
    private static (string Flow, bool Uniform) Flow(TabControl tabs, bool bare, bool vertical)
    {
        var panel = ItemLooks.Part<ItemsPresenter>(tabs, "PART_ItemsPresenter")?.Panel;
        if (panel is global::Avalonia.Controls.Primitives.UniformGrid)
        {
            return (ListWriters.Flow(panel), true);
        }

        if (panel is WrapPanel && bare && !vertical)
        {
            return (ListWriters.Flow(panel), false);
        }

        var flow = vertical ? "flex-direction:column;" : bare ? "flex-direction:row;flex-wrap:wrap;align-content:flex-start;" : "flex-direction:row;align-items:center;";
        return (flow + (panel is StackPanel { Spacing: > 0 } items ? $"gap:{CssValues.Px(items.Spacing)};" : string.Empty), false);
    }

    private static ChoiceMarkup Tab(HtmlContext context, Control container, bool bounded)
    {
        var shown = container.IsVisible || context.Flags.ShownInOther(container);
        if (shown)
        {
            context.Flags.Visit(container);
        }
        else
        {
            context.Flags.Skip(container);
        }

        var hidden = shown ? null : " hidden";
        return Holds(container)
            ? Tab("div", (container.IsEffectivelyEnabled ? null : " aria-disabled=\"true\"") + hidden, TabHeaders.Class(context, container, SelectedLook, bounded))
            : Tab("button type=\"button\"", (container.IsEffectivelyEnabled ? null : " disabled") + hidden, TabHeaders.Class(context, container, SelectedLook, bounded));
    }

    private static ChoiceMarkup Tab(string element, string? disabled, string name) =>
        new(
            string.Create(CultureInfo.InvariantCulture, $"<{element} role=\"tab\" aria-selected=\"false\" tabindex=\"-1\"{disabled} class=\"{name}\">"),
            string.Create(CultureInfo.InvariantCulture, $"<{element} role=\"tab\" aria-selected=\"true\" tabindex=\"0\"{disabled} class=\"{name}\">"),
            "<input type=\"hidden\"",
            element == "div" ? "</div>" : "</button>")
        { InputOnSelected = true };

    /// <summary>
    /// Whether a tab's header holds a control the web writes as an interactive element (a close button, a field), which
    /// HTML does not allow inside a <c>&lt;button&gt;</c>: the parser closes the tab at the inner button and the rest of
    /// the header falls out of the strip, so such a tab is a focusable <c>div</c> with the tab role (NAVIGATION-128).
    /// </summary>
    private static bool Holds(Control container) =>
        container.GetVisualDescendants().OfType<Control>().Any(static part => part is Button or ToggleButton or TextBox or ComboBox or RangeBase or AutoCompleteBox or CalendarDatePicker or NumericUpDown);

    private readonly record struct TabChoices(Slot? Items, ImmutableArray<ImmutableArray<IPlanNode>> Headers, ChoicePredicate Selected, SlotSpec? Selection);

    /// <summary>
    /// Where the control's padding goes, as Avalonia applies it only where its template reads it: around the strip and
    /// the panel when the part reading it holds both (a root border's <c>Padding="{TemplateBinding Padding}"</c>, as
    /// Avalonia's Simple theme draws it), on the panel or on the list when it holds only one; never for the selected
    /// content's hosts (Fluent's and Semi.Avalonia's <c>PART_SelectedContentHost</c> and the transition's
    /// <c>PART_SelectedContentHost2</c> take it as their margin, written with the host's own) or for the strip's border,
    /// whose own padding is written.
    /// </summary>
    private static (Thickness Around, Thickness List, Thickness Panel) Paddings(TabControl tabs, Border? strip)
    {
        var items = ItemLooks.Part<ItemsPresenter>(tabs, "PART_ItemsPresenter");
        var host = ItemLooks.Part<ContentPresenter>(tabs, "PART_SelectedContentHost");
        var readers = tabs.GetVisualDescendants().OfType<Control>().Where(part => ReferenceEquals(part.TemplatedParent, tabs) && !ReferenceEquals(part, strip)
            && part.Name?.StartsWith("PART_SelectedContentHost", StringComparison.Ordinal) != true
            && AvaloniaPropertyRegistry.Instance.GetRegistered(part).Any(property => BindingOperations.GetBindingExpressionBase(part, property) is { } expression
                && TemplateBindings.Reads(expression, tabs, TemplatedControl.PaddingProperty))).ToList();
        var around = readers.Exists(part => Holds(part, items) && Holds(part, host));
        var list = readers.Exists(part => Holds(part, items) && !Holds(part, host));
        var panel = readers.Exists(part => Holds(part, host) && !Holds(part, items));
        return (around ? tabs.Padding : default, list ? tabs.Padding : default, panel ? tabs.Padding : default);

        static bool Holds(Control part, Control? inner) => inner is not null && part.IsVisualAncestorOf(inner);
    }
}

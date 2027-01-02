using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Templating;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Templates;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A <c>TreeView</c> as nested lists: items with children are <c>&lt;details&gt;</c> branches, the others rows, each
/// indented by its level. A tree with a bound <c>ItemsSource</c> is planned as a <see cref="TreeNode"/>: per item
/// template (its <c>TreeDataTemplate</c>'s type), a branch and a leaf learned from items of the compiled tree, or from
/// an item whose children are set above their binding, and the branch writes its children with the same body. The tree
/// scrolls its items down as its template's <c>ScrollViewer</c> does (<c>TreeView.xaml:30-40</c>), unless its vertical scroll bar
/// is disabled, as a list box does.
/// </summary>
internal static class TreeWriters
{
    public static void WriteTreeView(HtmlContext context, TreeView tree, ParentKind parent)
    {
        var style = context.Box(tree, parent);
        BoxStyles.Fill(style, tree.Background, tree.BorderBrush, tree.BorderThickness, tree.CornerRadius, tree.Padding);
        style.Append(ScrollViewer.GetHorizontalScrollBarVisibility(tree) != ScrollBarVisibility.Disabled ? "overflow-x:clip;" : string.Empty);
        style.Append(ScrollViewer.GetVerticalScrollBarVisibility(tree) != ScrollBarVisibility.Disabled ? "overflow-y:auto;" : string.Empty);
        context.Sheet.AddRule("tv", ":where(ul.tv){list-style:none;margin:0;padding:0;display:flex;flex-direction:column;min-width:0}ul.tv summary>.chev{opacity:1}\n");
        context.Plan.Literal($"<ul class=\"{context.Classes(tree, "tv", style)}\" role=\"tree\" data-aioros-tree{(Selects(tree) ? " data-change" : string.Empty)}>");
        if (context.Plan.Planning && context.Plan.BoundPath(tree, ItemsControl.ItemsSourceProperty) is { } path)
        {
            Plan(context, tree, path);
        }
        else if (!context.Plan.Planning && LocalBindings.IsBound(tree, ItemsControl.ItemsSourceProperty))
        {
            WriteBound(context, tree);
        }
        else
        {
            WriteItems(context, ItemParts.Containers(tree));
        }

        context.Plan.Literal("</ul>");
    }

    private static void Plan(HtmlContext context, TreeView tree, string path)
    {
        var selected = LocalBindings.IsBound(tree, TreeView.SelectedItemProperty) ? context.Plan.BoundPath(tree, TreeView.SelectedItemProperty) : null;
        if (selected is null && (tree.SelectedItem is not null || LocalBindings.HasBinding(tree, TreeView.SelectedItemProperty)))
        {
            context.Plan.Fail("a TreeView with a bound ItemsSource and a selected item that is not bound to the model, which the plan cannot follow");
            return;
        }

        if (All(tree).Any(Expands))
        {
            context.Plan.Fail("a TreeView whose items' IsExpanded is bound two way: each toggle is posted to the engine, which loads what the model loads as it expands");
            return;
        }

        var field = Selects(tree) ? Reserved(context, tree) : null;

        var types = tree.ItemTemplate is null ? tree.DataTemplates.Select(Declared).OfType<Type>().ToList() : [];
        using var standIn = All(tree).Any() ? null : StandIn(tree, types);
        ImmutableArray<IPlanNode> body;
        if (types.Count == 0)
        {
            body = Case(context, [.. All(tree)]);
        }
        else
        {
            var cases = ImmutableArray.CreateBuilder<TypeCase>();
            foreach (var type in types)
            {
                cases.Add(new TypeCase(type, Case(context, [.. All(tree).Where(item => type.IsInstanceOfType(item.DataContext))])));
            }

            body = [new TypeSwitchNode(cases.ToImmutable())];
        }

        var source = SlotSpec.Bound(path);
        var selection = selected is null ? null : SlotSpec.Bound(selected);
        var node = new TreeNode(Slots.Getter(source), body) { Source = source, Selection = selection, Selected = selection is null ? null : Slots.Getter(selection), Field = field };
        context.Plan.Add(ItemIdentity.Keyed(context.Plan, node, ItemIdentity.Path(tree, All(tree).FirstOrDefault()?.DataContext)));
    }

    /// <summary>
    /// The data type a template of the tree declares, a <c>TreeDataTemplate</c>'s or a <c>DataTemplate</c>'s, which Avalonia
    /// picks for each item by its type in the order the tree holds them (Rota's rooms, each a branch, and their chores, each
    /// a leaf of a plain <c>DataTemplate</c>); nothing for a template that declares none.
    /// </summary>
    private static Type? Declared(global::Avalonia.Controls.Templates.IDataTemplate template) => template switch
    {
        TreeDataTemplate tree => tree.DataType,
        global::Avalonia.Markup.Xaml.Templates.DataTemplate plain => plain.DataType,
        _ => null,
    };

    /// <summary>
    /// A stand-in item of each template's declared data type in a tree that is empty as the page is compiled, so the
    /// plan learns the template as it does for a list (<see cref="StandIns"/>); none when no template declares one.
    /// </summary>
    private static IDisposable? StandIn(TreeView tree, List<Type> types)
    {
        var declared = types.Count > 0 ? types : (tree.ItemTemplate as TreeDataTemplate)?.DataType is { } type ? [type] : new List<Type>();
        if (declared.Count == 0)
        {
            return StandIns.Fill(tree);
        }

        var items = declared.Select(StandIns.Make).OfType<object>().ToArray();
        return items.Length == declared.Count ? StandIns.Fill(tree, items) : null;
    }

    /// <summary>
    /// The body of the items of one template: a branch and a leaf, each written when the item has children or has none,
    /// each learned from an item of its kind, or from another item of the template when the compiled tree has none.
    /// </summary>
    private static ImmutableArray<IPlanNode> Case(HtmlContext context, List<TreeViewItem> items)
    {
        if (items.Count == 0)
        {
            context.Plan.Fail("a TreeView with a bound ItemsSource and an item template no item of the compiled tree takes, which the plan cannot learn");
            return [];
        }

        var children = Children(context, items[0]);
        if (children is null)
        {
            return Learned(context, items[0], null);
        }

        var branch = Learned(context, items.Find(item => item.ItemCount > 0) ?? items[0], children);
        var leaf = Learned(context, items.Find(item => item.ItemCount == 0) ?? items[0], null);
        var test = SlotSpec.Bound(children) with { Kind = "test", Argument = "items" };
        var none = test with { Argument = "no-items" };
        return [new ConditionNode(Slots.Getter(test), branch) { Source = test }, new ConditionNode(Slots.Getter(none), leaf) { Source = none }];
    }

    /// <summary>The path of an item's children, from the binding its <c>TreeDataTemplate</c> gives its <c>ItemsSource</c>, or nothing when it has none.</summary>
    private static string? Children(HtmlContext context, TreeViewItem item)
    {
        context.Plan.Begin(item.DataContext);
        var path = LocalBindings.HasBinding(item, ItemsControl.ItemsSourceProperty) ? context.Plan.BoundPath(item, ItemsControl.ItemsSourceProperty) : null;
        context.Plan.End();
        return path;
    }

    /// <summary>Writes an item as the tree's body learns it: as a branch whose children are at the path, or as a leaf.</summary>
    private static ImmutableArray<IPlanNode> Learned(HtmlContext context, TreeViewItem item, string? children)
    {
        context.Plan.Begin(item.DataContext);
        WriteItem(context, item, children ?? Leaf);
        return context.Plan.End();
    }

    private const string Leaf = "";

    private static IEnumerable<TreeViewItem> All(ItemsControl owner)
    {
        foreach (var item in ItemParts.Containers(owner).OfType<TreeViewItem>())
        {
            yield return item;
            foreach (var inner in All(item))
            {
                yield return inner;
            }
        }
    }

    private static void WriteBound(HtmlContext context, TreeView tree)
    {
        var mark = context.Fields.EnterList();
        WriteItems(context, ItemParts.Containers(tree), ItemIdentity.Getter(ItemIdentity.Path(tree, All(tree).FirstOrDefault()?.DataContext)), true);
        context.Fields.LeaveList(mark);
    }

    private static void WriteItems(HtmlContext context, IReadOnlyList<Control> containers, ValueGetter? key = null, bool listed = false)
    {
        var outer = context.Fields.ItemKey;
        foreach (var item in containers.OfType<TreeViewItem>().Where(item => item.IsVisible))
        {
            if (listed)
            {
                context.EnterListItem(outer, key, item.DataContext);
            }

            WriteItem(context, item, null, key, listed);
        }

        if (listed)
        {
            context.EnterItem(outer);
        }
    }

    /// <summary>Writes an item: as Avalonia shows it, or, while a tree is planned, as a branch whose children are at the path (or a leaf, for an empty path) indented by the depth it is written at.</summary>
    private static void WriteItem(HtmlContext context, TreeViewItem item, string? planned = null, ValueGetter? key = null, bool listed = false)
    {
        var row = RowClass(context, item);
        var header = ItemLooks.Part<ContentPresenter>(item, "PART_HeaderPresenter");
        if (LocalBindings.IsBound(item, TreeViewItem.IsSelectedProperty))
        {
            context.Plan.Fail("TreeViewItem.IsSelected is bound");
        }

        var children = planned is null ? ItemParts.Containers(item) : [];
        if (planned is Leaf || (planned is null && children.Count == 0))
        {
            Open(context, item, planned is not null);
            context.Plan.Literal("><div class=\"");
            Classes(context, item, row, planned is not null);
            context.Plan.Literal("\" style=\"padding-left:");
            Indent(context, item, planned is not null);
            context.Plan.Literal("\"><span class=\"tvs\"></span>");
            WriteSelectable(context, item, header, planned is not null);
            context.Plan.Literal("</div></li>");
            return;
        }

        Open(context, item, planned is not null);
        context.Plan.Literal(Expands(item) ? "><details data-change" : "><details");
        WhileExpanded(context, item, " open");

        context.Plan.Literal("><summary class=\"");
        Classes(context, item, row, planned is not null);
        context.Plan.Literal("\" style=\"padding-left:");
        Indent(context, item, planned is not null);
        context.Plan.Literal($"\">{Chevron}");
        WriteSelectable(context, item, header, planned is not null);
        context.Plan.Literal("</summary>");
        WriteExpanded(context, item);
        context.Plan.Literal("<ul class=\"tv\" role=\"group\">");
        if (planned is null)
        {
            WriteItems(context, children, key, listed);
        }
        else
        {
            var source = SlotSpec.Bound(planned);
            context.Plan.Add(new BranchNode(Slots.Getter(source)) { Source = source });
        }

        context.Plan.Literal("</ul></details></li>");
    }

    /// <summary>
    /// An item's header, inside a label holding the tree's radio for the item when the tree posts its selection (its
    /// <c>SelectedItem</c> bound two way, or its <c>SelectionChanged</c> handled), as a press on an Avalonia tree item's
    /// header selects it: the radio carries the item's place among the written items (<see cref="Bind"/>).
    /// </summary>
    /// <summary>The field of a planned tree's radios, reserved as an item of its list as the engine's tree reserves it at its first item, which each item's radio names (<see cref="SameIdNode"/>).</summary>
    private static IdNode? Reserved(HtmlContext context, TreeView tree)
    {
        var mark = context.Fields.EnterList();
        context.Plan.Begin(context.Plan.Scope);
        context.ReserveField(tree, Key(tree));
        var reserved = context.Plan.End();
        context.Fields.LeaveList(mark);
        return reserved.OfType<IdNode>().FirstOrDefault();
    }

    private static string Key(TreeView tree) => "tree" + RuntimeHelpers.GetHashCode(tree).ToString(CultureInfo.InvariantCulture);

    /// <summary>An item's <c>&lt;li role="treeitem"&gt;</c>, left open, selected or not as its row when its tree posts its selection (ITEMS-349).</summary>
    private static void Open(HtmlContext context, TreeViewItem item, bool planned)
    {
        context.Plan.Literal("<li role=\"treeitem\"");
        if (item.FindLogicalAncestorOfType<TreeView>() is not { } tree || !Selects(tree))
        {
            return;
        }

        if (planned)
        {
            context.Plan.Add(new TreeSelectedNode(" aria-selected=\"true\"", " aria-selected=\"false\""));
            return;
        }

        context.Plan.Literal(item.IsSelected ? " aria-selected=\"true\"" : " aria-selected=\"false\"");
    }

    /// <summary>A row's classes: selected while it is the tree's selected item, the model's as a planned tree writes it (<see cref="TreeSelectedNode"/>).</summary>
    private static void Classes(HtmlContext context, TreeViewItem item, string row, bool planned)
    {
        if (planned)
        {
            context.Plan.Add(new TreeSelectedNode(CssValues.Join(row, "sel"), row));
            return;
        }

        context.Plan.Literal(item.IsSelected ? CssValues.Join(row, "sel") : row);
    }

    private static void WriteSelectable(HtmlContext context, TreeViewItem item, ContentPresenter? header, bool planned)
    {
        if (item.FindLogicalAncestorOfType<TreeView>() is not { } tree || !Selects(tree))
        {
            OneLineTexts.Write(context, header, item.Header, () => ItemParts.Content(context, header, ParentKind.Row), Scrolled(item));
            return;
        }

        var key = Key(tree);
        context.Plan.Literal("<label class=\"tvl\"><input type=\"radio\" hidden name=\"f");
        if (context.Fields.Contains(tree))
        {
            context.Plan.Add(new SameIdNode(key));
        }
        else
        {
            context.Field(tree, key);
        }

        if (planned)
        {
            context.Plan.Literal("\" value=\"");
            context.Plan.Add(TreeIndexNode.Instance);
            context.Plan.Add(new TreeSelectedNode("\" checked>", "\">"));
        }
        else
        {
            context.Plan.Literal(string.Create(CultureInfo.InvariantCulture, $"\" value=\"{Written(tree).IndexOf(item)}\"{(item.IsSelected ? " checked" : string.Empty)}>"));
        }

        context.Sheet.AddRule("tvl", "label.tvl{display:contents;cursor:inherit}\n");
        OneLineTexts.Write(context, header, item.Header, () => ItemParts.Content(context, header, ParentKind.Row), Scrolled(item));
        context.Plan.Literal("</label>");
    }

    /// <summary>Writes, right after a branch's summary, the hidden check box that posts its <c>IsExpanded</c> when it is bound two way, checked while it is expanded; the framework's script checks it as the details toggle and posts it.</summary>
    private static void WriteExpanded(HtmlContext context, TreeViewItem item)
    {
        if (!Expands(item))
        {
            return;
        }

        context.Plan.Literal("<input type=\"checkbox\" hidden name=\"f");
        context.Field(item);
        context.Plan.Literal("\"");
        WhileExpanded(context, item, " checked");
        context.Plan.Literal(">");
    }

    private static void WhileExpanded(HtmlContext context, TreeViewItem item, string text)
    {
        var negated = NegatedStates.Write(context, item, TreeViewItem.IsExpandedProperty, text);
        if (!negated && context.Plan.Planning && context.Plan.BoundPath(item, TreeViewItem.IsExpandedProperty) is { } open)
        {
            context.Plan.Add(new ConditionNode(PropertyPaths.Getter(open), [new LiteralNode(text)]) { Source = SlotSpec.Bound(open) });
        }
        else if (!negated && item.IsExpanded)
        {
            context.Plan.Literal(text);
        }
    }

    /// <summary>
    /// Whether an item a bound tree generates has its <c>IsExpanded</c> bound two way, so its toggle is posted for the
    /// children its model loads as it expands (ITEMS-208); an item the page writes out holds its children already.
    /// </summary>
    private static bool Expands(TreeViewItem item) =>
        ItemsControl.ItemsControlFromItemContainer(item) is { ItemsSource: not null } && LocalBindings.Of(item, TreeViewItem.IsExpandedProperty) is { } binding && BindingModes.WritesToSource(binding);

    private static bool Selects(TreeView tree) =>
        (LocalBindings.Of(tree, TreeView.SelectedItemProperty) is { } binding && BindingModes.WritesToSource(binding)) || ChangedFields.Handled(tree);

    /// <summary>The items the tree writes, in the order it writes them: each shown item, then the items of its children it shows.</summary>
    private static List<TreeViewItem> Written(ItemsControl owner) =>
        [.. ItemParts.Containers(owner).OfType<TreeViewItem>().Where(item => item.IsVisible).SelectMany(item => (IEnumerable<TreeViewItem>)[item, .. Written(item)])];

    /// <summary>
    /// Gives a tree the item its posted radio names, alone, as a press on its header selects it: Avalonia's tree adds an
    /// item whose own <c>IsSelected</c> turns on to the items selected already and keeps its <c>SelectedItem</c>, so the
    /// tree's selection is set to the item itself.
    /// </summary>
    public static void Bind(TreeView tree, string? value)
    {
        if (Selects(tree) && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && Written(tree) is var items && index < items.Count)
        {
            var container = items[index];
            tree.SetCurrentValue(TreeView.SelectedItemProperty, ItemsControl.ItemsControlFromItemContainer(container)?.ItemFromContainer(container) ?? container);
        }
    }

    /// <summary>Gives a tree item whose <c>IsExpanded</c> is bound two way the state a post carries: expanded while its check box is posted.</summary>
    public static void BindExpanded(TreeViewItem item, string? value)
    {
        if (Expands(item))
        {
            item.SetCurrentValue(TreeViewItem.IsExpandedProperty, value is not null);
        }
    }

    /// <summary>The indent of an item's row: its level's, or, while a tree is planned, the depth it is written at on each render.</summary>
    private static void Indent(HtmlContext context, TreeViewItem item, bool planned)
    {
        var indent = item.TryFindResource("TreeViewItemIndent", item.ActualThemeVariant, out var value) && value is double size ? size : 16;
        if (planned)
        {
            context.Plan.Add(new DepthNode(indent, Offset));
        }
        else
        {
            context.Plan.Literal(DepthNode.Pixels(item.Level, indent, Offset));
        }
    }

    /// <summary>Fluent's collapsed chevron (<c>TreeViewItemCollapsedChevronPathData</c>) stretched uniformly in its 12 px toggle, turned to point down by its open details (ITEMS-370).</summary>
    private const string Chevron = "<svg class=\"chev\" viewBox=\"0 0 10 20\" width=\"12\" height=\"12\" fill=\"currentColor\" aria-hidden=\"true\"><path d=\"M1,0 10,10 1,20 0,19 8,10 0,1Z\"/></svg>";

    private const double Offset = 12;

    private static string RowClass(HtmlContext context, TreeViewItem item)
    {
        var style = new StringBuilder("display:flex;flex-direction:row;align-items:center;gap:12px;cursor:pointer;");
        BoxStyles.Font(style, item.FontSize, item.FontWeight, null);
        style.Append(item.MinHeight > 0 ? $"min-height:{CssValues.Px(item.MinHeight)};" : string.Empty);
        context.Sheet.AddRule("tvs", ".tvs{width:12px;flex-shrink:0}\n");
        if (ItemLooks.Part<Border>(item, "PART_LayoutRoot") is not { } root || ItemLooks.Part<ContentPresenter>(item, "PART_HeaderPresenter") is not { } header)
        {
            return context.Sheet.Class(null, style);
        }

        style.Append(root.CornerRadius != default ? $"border-radius:{CssValues.Px(root.CornerRadius.TopLeft)};" : string.Empty);
        return CssValues.Join(context.Sheet.Class(ItemLooks.Class(context, item, root, header, ItemLooks.Marked, hoverOnPart: true), style), Stretched(context, header));
    }

    /// <summary>
    /// The class that stretches a header across the rest of its row, as Fluent's template lays the header presenter in
    /// the star column of the item's <c>Auto, *</c> grid, stretched by the item's own alignment, and the presenter stretches
    /// its content (Rota's room, a <c>*,Auto</c> grid whose count sits at the row's right edge); nothing for a header that
    /// is placed at its width or is not a panel (a text, written as the row's own text).
    /// </summary>
    private static string? Stretched(HtmlContext context, ContentPresenter header)
    {
        if (header.HorizontalAlignment != HorizontalAlignment.Stretch || header.HorizontalContentAlignment != HorizontalAlignment.Stretch || header.Child is not Panel { HorizontalAlignment: HorizontalAlignment.Stretch })
        {
            return null;
        }

        context.Sheet.AddRule("tvg", $"{ItemLooks.Through(".tvg>:last-child")},{ItemLooks.Through(".tvg>.tvl>:last-child")}{{flex:1 1 0%;min-width:0}}\n");
        return "tvg";
    }

    /// <summary>
    /// Whether the tree's scroll viewer measures its items at any width, which a disabled horizontal scroll bar bounds to
    /// the tree's; the scroll viewer clips them at the tree's border (<c>TreeView.xaml</c>), as the tree's <c>overflow-x:clip</c> does.
    /// </summary>
    private static bool Scrolled(TreeViewItem item) =>
        item.FindLogicalAncestorOfType<TreeView>() is not { } tree || ScrollViewer.GetHorizontalScrollBarVisibility(tree) != ScrollBarVisibility.Disabled;
}

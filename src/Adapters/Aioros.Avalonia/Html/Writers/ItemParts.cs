using Avalonia.Data;
using System.Collections.Immutable;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Templating;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Threading;

namespace Aioros.Avalonia.Html.Writers;

internal static class ItemParts
{
    public const string HiddenInput = "vh";

    /// <summary>
    /// While a plan is recorded, a stand-in item in a bound list that is empty (<see cref="StandIns"/>), so the list's
    /// writer learns its item's look and template; nothing otherwise.
    /// </summary>
    public static IDisposable? StandIn(HtmlContext context, ItemsControl items) =>
        context.Plan.Planning && items.ItemCount == 0 && LocalBindings.IsBound(items, ItemsControl.ItemsSourceProperty) ? StandIns.Fill(items) : null;

    public static IReadOnlyList<Control> Containers(ItemsControl items)
    {
        if (items.ItemsPanelRoot is VirtualizingPanel virtualizing and not Panels.WindowedPanel)
        {
            var orientation = virtualizing is VirtualizingStackPanel stack ? stack.Orientation : Orientation.Horizontal;
            items.ItemsPanel = new Panels.RealizedItems(orientation, virtualizing is VirtualizingStackPanel && items is ListBox && (items.ItemCount > ListWindows.First || (items.ItemsSource is not null && items is not TableView && !ItemPositions.CountsChildren(items))));
            Dispatcher.UIThread.RunJobs();
            ThemeLooks.ExpandTemplates(items);
        }

        if (items.ItemsPanelRoot is Panels.WindowedPanel window)
        {
            window.Follow();
            ThemeLooks.ExpandTemplates(window);
        }

        return [.. Enumerable.Range(0, items.ItemCount).Select(items.ContainerFromIndex).OfType<Control>()];
    }

    /// <summary>Whether a list virtualizes its items, as a list box's stack does, so a long one is written in a window (<see cref="ListWindows"/>).</summary>
    public static bool Virtualizes(ItemsControl items) => items.ItemsPanelRoot is VirtualizingStackPanel or Panels.WindowedPanel || items.ItemsPanel is Panels.RealizedItems;

    /// <summary>
    /// <c> data-change</c> when the selection is bound two-way, so the model follows it: the framework's script posts the
    /// selection when it changes in the browser (LiveView's <c>phx-change</c>, htmx's <c>hx-trigger="change"</c>), and the
    /// answer shows what depends on it, such as a command it enables or a text bound to the selected item.
    /// </summary>
    public static string PostsChange(SelectingItemsControl list) =>
        new global::Avalonia.AvaloniaProperty[] { SelectingItemsControl.SelectedIndexProperty, SelectingItemsControl.SelectedItemProperty, SelectingItemsControl.SelectedValueProperty }
            .Any(property => (LocalBindings.Of(list, property) ?? (list.TemplatedParent is null ? null : BindingOperations.GetBindingExpressionBase(list, property))) is { } binding && BindingModes.WritesToSource(binding))
            || ChangedFields.Handled(list)
            || (list is ListBox { SelectionMode: var mode } && mode.HasFlag(SelectionMode.Multiple) && SelectsModels(list))
            ? " data-change"
            : string.Empty;

    /// <summary>Whether a realized item's <c>IsSelected</c> is bound two-way, as a container style binds it to each item's own flag.</summary>
    private static bool SelectsModels(SelectingItemsControl list) =>
        list.ContainerFromIndex(0) is ListBoxItem container
        && BindingOperations.GetBindingExpressionBase(container, ListBoxItem.IsSelectedProperty) is { } binding
        && BindingModes.WritesToSource(binding);

    /// <summary>The mark of a list whose wrap panel the fit module narrows to its widest line (<see cref="Panels.WrappedTexts.Items"/>).</summary>
    public static string Shrinks(HtmlContext context, ItemsControl list) => Panels.WrappedTexts.Items(context, list, list.ItemsPanelRoot);

    public static string Input(HtmlContext context, bool multiple)
    {
        context.Sheet.AddRule(
            HiddenInput,
            $".{HiddenInput}{{position:absolute;opacity:0;width:1px;height:1px;margin:0;padding:0;border:0;pointer-events:none}}:has(>.{HiddenInput}:focus-visible){{outline:2px solid;outline-offset:-2px}}\n");
        return $"<input type=\"{(multiple ? "checkbox" : "radio")}\" class=\"{HiddenInput}\"";
    }

    public static (Slot? Items, ImmutableArray<ImmutableArray<IPlanNode>> Bodies) Bodies(HtmlContext context, ItemsControl control, IReadOnlyList<Control> containers, Action<Control> write)
    {
        if (context.Plan.Planning && context.Plan.BoundPath(control, ItemsControl.ItemsSourceProperty) is { } path)
        {
            return (Slots.Path(path), Planned(context, control, containers, write));
        }

        var bound = !context.Plan.Planning && LocalBindings.IsBound(control, ItemsControl.ItemsSourceProperty);
        var key = bound ? ItemIdentity.Getter(ItemIdentity.Path(control, containers.Count == 0 ? null : containers[0].DataContext)) : null;
        var mark = bound ? context.Fields.EnterList() : default;
        var outer = context.Fields.ItemKey;
        var bodies = ImmutableArray.CreateBuilder<ImmutableArray<IPlanNode>>(containers.Count);
        foreach (var container in containers)
        {
            context.Plan.Begin(context.Plan.Scope);
            if (bound)
            {
                context.EnterListItem(outer, key, container.DataContext);
            }

            write(container);
            if (bound)
            {
                context.EnterItem(outer);
            }

            bodies.Add(context.Plan.End());
        }

        if (bound)
        {
            context.Fields.LeaveList(mark);
        }

        return (null, bodies.MoveToImmutable());
    }

    /// <summary>The planned item of a bound list, learned from its first container, or one body per template its selector holds (<see cref="Templating.ChosenContainers"/>).</summary>
    private static ImmutableArray<ImmutableArray<IPlanNode>> Planned(HtmlContext context, ItemsControl control, IReadOnlyList<Control> containers, Action<Control> write)
    {
        if (Templating.ChosenContainers.Body(context, control, containers, write) is { } chosen)
        {
            return [chosen];
        }

        if (containers.Count == 0)
        {
            context.Plan.Fail("an empty list: there is no item to learn the item template from");
            return [];
        }

        context.Plan.Begin(containers[0].DataContext);
        context.Fields.EnterPlannedItem();
        write(containers[0]);
        context.Fields.LeavePlannedItem();
        return [context.Plan.End()];
    }

    public static (ChoicePredicate Predicate, SlotSpec? Spec) Selection(HtmlContext context, SelectingItemsControl list, bool repeat)
    {
        if (context.Plan.Planning && context.Plan.BoundPath(list, SelectingItemsControl.SelectedIndexProperty) is { } index)
        {
            return Described(new SlotSpec("index-path", index));
        }

        if (context.Plan.Planning && context.Plan.BoundPath(list, SelectingItemsControl.SelectedItemProperty) is { } path)
        {
            return ByItem(list, repeat, path);
        }

        if (context.Plan.Planning && (ByValue(context, list, repeat) ?? (list is ListBox && LocalBindings.IsBound(list, ListBox.SelectedItemsProperty) ? ChosenItems(context, list, repeat) : null)) is { } chosen)
        {
            return chosen;
        }

        if (list is ListBox && context.Plan.PathOf(list, ListBox.SelectedItemsProperty) is { } local && Runtime.Slots.LocalPaths.TryRead(local, out _))
        {
            return Described(new SlotSpec("indexes-path", local));
        }

        IEnumerable<int> selected = list is ListBox box ? box.Selection.SelectedIndexes : [list.SelectedIndex];
        return Described(new SlotSpec("indexes") { Values = [.. selected.Select(at => at.ToString(System.Globalization.CultureInfo.InvariantCulture))] });
    }

    /// <summary>
    /// The selection of a list whose <c>SelectedItems</c> is bound to a model collection: an item is selected while the
    /// collection holds it, matched as Avalonia's selection model matches it; nothing (and a plan failure) for a path the
    /// plan cannot follow.
    /// </summary>
    private static (ChoicePredicate Predicate, SlotSpec? Spec)? ChosenItems(HtmlContext context, SelectingItemsControl list, bool repeat)
    {
        if (context.Plan.BoundPath(list, ListBox.SelectedItemsProperty) is not { } path)
        {
            context.Plan.Fail("ListBox.SelectedItems is bound to a path the plan cannot follow");
            return null;
        }

        if (repeat)
        {
            return Described(new SlotSpec("items-path", path));
        }

        var items = list.Items.ToArray();
        var selected = PropertyPaths.Getter(path);
        return ((scope, position, _) => position < items.Length && selected(scope) is System.Collections.IEnumerable chosen && chosen.Cast<object?>().Contains(items[position]), null);
    }

    /// <summary>
    /// The member of an item a plan reads whether its input is disabled, learned from the container written in the item's
    /// scope (a style binding <c>ListBoxItem.IsEnabled</c> to the item, a taken seat); null when it is not bound, failing
    /// the plan when it is bound to a path the plan cannot follow or disabled without a binding (ITEMS-304).
    /// </summary>
    public static SlotSpec? LearnDisabled(HtmlContext context, ItemsControl list, Control container)
    {
        if (!context.Plan.Planning || !LocalBindings.IsBound(list, ItemsControl.ItemsSourceProperty))
        {
            return null;
        }

        if (!LocalBindings.IsBound(container, global::Avalonia.Input.InputElement.IsEnabledProperty))
        {
            if (!container.IsEnabled)
            {
                context.Plan.Fail("a list's item is disabled without a binding the plan can follow");
            }

            return null;
        }

        if (context.Plan.BoundPath(container, global::Avalonia.Input.InputElement.IsEnabledProperty) is { } path)
        {
            return new SlotSpec("item-false", path);
        }

        context.Plan.Fail("ListBoxItem.IsEnabled is bound to a path the plan cannot follow");
        return null;
    }

    /// <summary>The positions of a written list's disabled containers, or null when every one is enabled (ITEMS-304).</summary>
    public static SlotSpec? DisabledAt(IReadOnlyList<Control> containers)
    {
        var off = Enumerable.Range(0, containers.Count).Where(index => !containers[index].IsEnabled).ToList();
        return off.Count == 0 ? null : new SlotSpec("indexes") { Values = [.. off.Select(at => at.ToString(System.Globalization.CultureInfo.InvariantCulture))] };
    }

    public static ContentPresenter? Presenter(Control container, string name) =>
        container as ContentPresenter ?? ItemLooks.Part<ContentPresenter>(container, name);

    public static void Content(HtmlContext context, ContentPresenter? presenter, ParentKind parent, bool looked = false)
    {
        if (presenter is null)
        {
            return;
        }

        if (presenter.Child is { } child && !IsPlainText(presenter, child))
        {
            if (looked)
            {
                context.WriteInItem(presenter, child, parent);
            }
            else
            {
                context.Write(child, parent);
            }

            return;
        }

        StyledTexts.Write(context, presenter, () =>
        {
            if (context.Plan.Planning && presenter.Content is not null && ReferenceEquals(presenter.Content, context.Plan.Scope))
            {
                context.Plan.Add(new ValueNode(Slots.Self.Getter) { Source = Slots.Self.Spec });
            }
            else
            {
                context.Plan.Text(PlanValues.Format(presenter.Content));
            }
        });
    }

    public static IReadOnlyList<int> Indices(string? value) => Runtime.Slots.FieldValues.Indices(value);

    private static (ChoicePredicate Predicate, SlotSpec? Spec) ByItem(SelectingItemsControl list, bool repeat, string path)
    {
        if (repeat)
        {
            return Described(new SlotSpec("item-path", path));
        }

        var items = list.Items.ToArray();
        if (items.All(item => item is string))
        {
            return Described(new SlotSpec("item-text", path) { Values = [.. items.Cast<string>()] });
        }

        var selectedItem = PropertyPaths.Getter(path);
        return ((scope, position, _) => position < items.Length && Equals(selectedItem(scope), items[position]), null);
    }

    /// <summary>The selection of a bound list selected by value: an item is selected while its value is the model's.</summary>
    private static (ChoicePredicate Predicate, SlotSpec? Spec)? ByValue(HtmlContext context, SelectingItemsControl list, bool repeat) =>
        repeat && context.Plan.BoundPath(list, SelectingItemsControl.SelectedValueProperty) is { } value && ValueMember(list) is { } member
            ? Described(new SlotSpec("value-path", value) { Values = [member] })
            : null;

    /// <summary>
    /// The member of each item a list selected by value reads (its <c>SelectedValueBinding</c>'s path, as React Select's
    /// <c>getOptionValue</c> and a <c>&lt;select&gt;</c>'s option values name it), or nothing when it is not a plain path of the
    /// item.
    /// </summary>
    public static string? ValueMember(SelectingItemsControl list) => (list.SelectedValueBinding switch
    {
        global::Avalonia.Data.ReflectionBinding { Converter: null, StringFormat: null } reflected => reflected.Path,
        global::Avalonia.Data.CompiledBinding { Converter: null, StringFormat: null } compiled => compiled.Path?.ToString(),
        _ => null,
    }) is { } path && Plans.ElementBindings.IsSimplePath(path) ? path : null;

    private static (ChoicePredicate Predicate, SlotSpec? Spec) Described(SlotSpec spec) => (Slots.Predicate(spec), spec);

    private static bool IsPlainText(ContentPresenter presenter, Control child) =>
        child is TextBlock text && presenter.Content is not Control && !LocalBindings.IsBound(text, TextBlock.TextProperty)
        && string.Equals(text.Text, PlanValues.Format(presenter.Content), StringComparison.Ordinal);
}

using System.Text;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// The looks a list's styles give its items' content while an item is selected or pointed at
/// (<c>ListBoxItem:selected Ellipse.ring</c>): each item's content is written as it is in neither state, and each state's
/// changes are rules under the item's label in that state (its radio checked, the pointer over it), so every item writes
/// the same content whatever its state and the plan learns it once, as Avalonia restyles the content when the state changes.
/// A property of the content bound to its item's selection (<c>$parent[ListBoxItem].IsSelected</c>) is written the same
/// way: at its unselected value, its selected value a rule under the checked label (ITEMS-163). An element both states
/// restyle carries the class of each (ITEMS-301), and the parts of a templated control in the content take the looks
/// its template binds to the properties the state changes (<c>ListBoxItem:selected v|SeatTile</c>, ITEMS-303).
/// </summary>
internal static class ItemStates
{
    private static readonly (string Pseudo, string Selector)[] States = [(":selected", "label:has(>input:checked)"), (":pointerover", "label:hover")];

    private static readonly (string Pseudo, string Selector)[] TabStates = [(":selected", "[role=tab][aria-selected=true]"), (":pointerover", "[role=tab]:hover")];

    public static void Write(HtmlContext context, Control container, Action write) => Write(context, container, write, States);

    /// <summary>A tab header's content, each state's changes a rule under the tab in that state, selected or pointed at (<c>TabItem:selected TextBlock</c>, ENGINE-976).</summary>
    public static void WriteTab(HtmlContext context, Control container, Action write) => Write(context, container, write, TabStates);

    private static void Write(HtmlContext context, Control container, Action write, (string Pseudo, string Selector)[] states)
    {
        if (Writers.ItemParts.Presenter(container, "PART_ContentPresenter")?.Child is not { } content)
        {
            write();
            return;
        }

        var elements = content.GetSelfAndLogicalDescendants().Concat(content.GetVisualDescendants()).OfType<Control>().Distinct().ToList();
        var bound = SelectedBindings.Of(container, elements);
        if (!Styled(container) && bound.Count == 0)
        {
            write();
            return;
        }

        var classes = (IPseudoClasses)container.Classes;
        var held = states.Where(state => container.Classes.Contains(state.Pseudo)).Select(state => state.Pseudo).ToList();
        var unselected = SelectedBindings.Hold(bound, selected: false);
        try
        {
            Still(elements, () => held.ForEach(pseudo => classes.Remove(pseudo)));
            Register(context, container, elements, classes, bound, states);
            write();
            Still(elements, () => held.ForEach(classes.Add));
        }
        finally
        {
            unselected.Dispose();
        }
    }

    private static void Register(HtmlContext context, Control container, List<Control> elements, IPseudoClasses classes, IReadOnlyList<SelectedBinding> bound, (string Pseudo, string Selector)[] states)
    {
        context.ForgetStateClasses(container);
        var rules = new StringBuilder();
        var names = new Dictionary<Control, List<string>>();
        Still(elements, () =>
        {
            var normal = elements.Select(StateStyles.Snapshot).ToList();
            foreach (var (pseudo, selector) in states)
            {
                classes.Add(pseudo);
                var selected = pseudo == ":selected" ? SelectedBindings.Hold(bound, selected: true) : null;
                var changed = elements.Select(StateStyles.Snapshot).ToList();
                selected?.Dispose();
                classes.Remove(pseudo);
                for (var index = 0; index < elements.Count; index++)
                {
                    if (StateStyles.Difference(normal[index], changed[index]) is { Length: > 0 } difference)
                    {
                        var name = "d" + CssValues.Hash(selector + difference);
                        if (!names.TryGetValue(elements[index], out var given))
                        {
                            given = [];
                            names[elements[index]] = given;
                        }

                        given.Add(name);
                        rules.Append(selector).Append(" .").Append(name).Append('{').Append(difference).Append("}\n");
                    }
                }
            }
        });
        foreach (var (element, given) in names)
        {
            context.AddStateClass(element, string.Join(' ', given), container);
        }

        if (rules.Length > 0)
        {
            context.Sheet.AddRule("is" + CssValues.Hash(rules.ToString()), rules.ToString());
        }
    }

    /// <summary>Runs the change with the elements' transitions held, so their looks change at once rather than easing.</summary>
    private static void Still(List<Control> elements, Action change)
    {
        var still = elements.Select(element => element.SetValue(Animatable.TransitionsProperty, null, global::Avalonia.Data.BindingPriority.Animation)).ToList();
        try
        {
            change();
        }
        finally
        {
            still.ForEach(release => release?.Dispose());
        }
    }

    /// <summary>Whether a style reaches inside the item in one of these states (<c>ListBoxItem:selected Ellipse</c>).</summary>
    private static bool Styled(Control container)
    {
        var sources = new List<IStyle>();
        for (StyledElement? element = container; element is not null; element = element.Parent as StyledElement)
        {
            sources.AddRange(element.Styles);
        }

        sources.AddRange(Application.Current?.Styles ?? []);
        var name = container.GetType().Name;
        return Flatten(sources).OfType<Style>().Select(style => style.Selector?.ToString() ?? string.Empty)
            .Any(selector => States.Any(state => selector.Contains(name + state.Pseudo + " ", StringComparison.Ordinal)));
    }

    private static IEnumerable<IStyle> Flatten(IEnumerable<IStyle> styles) =>
        styles.SelectMany(style => style is Styles nested ? Flatten(nested) : [style]);
}

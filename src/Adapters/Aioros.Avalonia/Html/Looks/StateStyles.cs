using System.Text;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Aioros.Avalonia.Controls;

namespace Aioros.Avalonia.Html.Looks;

internal static class StateStyles
{
    private static readonly (string Pseudo, string Selector)[] States = [(":pointerover", ":hover"), (":pressed", ":active"), (":current", "[aria-current=\"page\"]"), (":focus-within", ":focus-within"), (":focus-visible", ":focus-visible")];

    /// <summary>The states of a button, which Avalonia never points at or presses while it is disabled.</summary>
    private static readonly (string Pseudo, string Selector)[] ButtonStates = [(":pointerover", ":not(:disabled):hover"), (":pressed", ":not(:disabled):active"), .. States[2..]];

    public static void Register(HtmlContext context, Control container)
    {
        context.ForgetStateClasses(container);
        if (!HasStateStyles(container))
        {
            return;
        }

        var elements = container.GetLogicalDescendants().OfType<Control>().Prepend(container).ToList();
        var still = elements.Select(element => element.SetValue(Animatable.TransitionsProperty, null, global::Avalonia.Data.BindingPriority.Animation)).ToList();
        try
        {
            Register(context, container, elements, States);
        }
        finally
        {
            still.ForEach(release => release?.Dispose());
        }
    }

    /// <summary>
    /// The looks a button's styles give its content in its states (<c>Button.link:pointerover TextBlock</c>), as rules on
    /// its element for the content written inside it (MOTION-04); the button's own look in its states is its theme's
    /// (<see cref="ThemeLooks"/>), so no rule is written for the button itself.
    /// </summary>
    public static void RegisterContent(HtmlContext context, Control container)
    {
        context.ForgetStateClasses(container);
        if (!HasStateStyles(container))
        {
            return;
        }

        var elements = container.GetLogicalDescendants().OfType<Control>().Prepend(container).ToList();
        var still = elements.Select(element => element.SetValue(Animatable.TransitionsProperty, null, global::Avalonia.Data.BindingPriority.Animation)).ToList();
        try
        {
            Register(context, container, elements, ButtonStates, Toggle(container), own: false);
        }
        finally
        {
            still.ForEach(release => release?.Dispose());
        }
    }

    /// <summary>
    /// The looks a toggle's styles give its content in its states (<c>ToggleButton.step:checked Border.led</c>), as rules
    /// on its element for the content written inside it: pointed at and pressed as a button's, and checked while its hidden
    /// check box is (<c>:has(&gt;input:checked)</c>), so each item of a list of toggles lights as the visitor checks it,
    /// before the post, as Avalonia restyles it at once. The toggle is held unchecked until the returned scope ends, so its
    /// content is written at rest, the same for every item whatever it holds. A part a state shows that is hidden at rest
    /// (<c>ToggleButton.play:checked Path.pause</c>) is written, hidden by a rule while the toggle is in none of the states
    /// that show it, and a part a state hides is hidden by a rule in that state (BUTTONS-302).
    /// </summary>
    public static IDisposable? RegisterToggleContent(HtmlContext context, ToggleButton toggle)
    {
        context.ForgetStateClasses(toggle);
        if (!HasStateStyles(toggle, ToggleStates))
        {
            return null;
        }

        var classes = (IPseudoClasses)toggle.Classes;
        var checkedNow = toggle.Classes.Contains(":checked");
        var indeterminate = toggle.Classes.Contains(":indeterminate");
        void Rest()
        {
            classes.Remove(":checked");
            classes.Remove(":indeterminate");
            classes.Add(":unchecked");
        }

        Rest();
        var buttonStates = Toggle(toggle);
        var elements = toggle.GetLogicalDescendants().OfType<Control>().Prepend(toggle).ToList();
        var still = elements.Select(element => element.SetValue(Animatable.TransitionsProperty, null, global::Avalonia.Data.BindingPriority.Animation)).ToList();
        var revealed = new Dictionary<Control, List<string>>();
        try
        {
            Register(context, toggle, elements, ToggleStates, (on, pseudo) =>
            {
                if (pseudo != ":checked")
                {
                    buttonStates(on, pseudo);
                    return;
                }

                classes.Set(":checked", on);
                classes.Set(":unchecked", !on);
            }, own: false, revealed);
        }
        finally
        {
            still.ForEach(release => release?.Dispose());
        }

        var shown = revealed.Keys.Select(element => element.SetValue(Visual.IsVisibleProperty, true, global::Avalonia.Data.BindingPriority.Animation)).ToList();
        return new Restored(() =>
        {
            shown.ForEach(release => release?.Dispose());
            classes.Set(":checked", checkedNow);
            classes.Set(":indeterminate", indeterminate);
            classes.Set(":unchecked", !checkedNow && !indeterminate);
        });
    }

    private static readonly (string Pseudo, string Selector)[] ToggleStates = [.. ButtonStates, (":checked", ":has(>input:checked)")];

    private const string Display = "display";

    private const string Visible = "visible";

    private sealed class Restored(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }

    /// <summary>
    /// The looks a templated control's own theme gives its template's parts in its states (a non-Fluent date picker's
    /// field and icon while it is pointed at, Semi.Avalonia's), as rules on its element for the parts written inside it;
    /// <paramref name="states"/> names other states and the selectors they are written under (a copying button's
    /// <c>:copied</c> under <c>[data-copied]</c>).
    /// </summary>
    public static void RegisterTemplate(HtmlContext context, TemplatedControl control, (string Pseudo, string Selector)[]? states = null)
    {
        context.ForgetStateClasses(control);
        var elements = control.GetVisualDescendants().OfType<Control>().Prepend(control).ToList();
        var still = elements.Select(element => element.SetValue(Animatable.TransitionsProperty, null, global::Avalonia.Data.BindingPriority.Animation)).ToList();
        try
        {
            Register(context, control, elements, states ?? States);
        }
        finally
        {
            still.ForEach(release => release?.Dispose());
        }
    }

    /// <summary>
    /// The look a control's own class gives it and its parts (a code slot's <c>active</c>), as a rule under
    /// <paramref name="selector"/>, which the framework's script sets on its element.
    /// </summary>
    public static void RegisterClass(HtmlContext context, Control control, string name, string selector)
    {
        if (control.Classes.Contains(name))
        {
            return;
        }

        var elements = control.GetVisualDescendants().OfType<Control>().Prepend(control).ToList();
        var still = elements.Select(element => element.SetValue(Animatable.TransitionsProperty, null, global::Avalonia.Data.BindingPriority.Animation)).ToList();
        try
        {
            Register(context, control, elements, [(name, selector)], (on, state) =>
            {
                if (on)
                {
                    control.Classes.Add(state);
                }
                else
                {
                    control.Classes.Remove(state);
                }
            });
        }
        finally
        {
            still.ForEach(release => release?.Dispose());
        }
    }

    private static void Register(HtmlContext context, Control container, List<Control> elements, (string Pseudo, string Selector)[] states) =>
        Register(context, container, elements, states, Toggle(container));

    private static void Register(HtmlContext context, Control container, List<Control> elements, (string Pseudo, string Selector)[] states, Action<bool, string> toggle, bool own = true, Dictionary<Control, List<string>>? revealed = null)
    {
        var normal = elements.Select(Snapshot).ToList();
        var rules = new StringBuilder();
        var parts = new Dictionary<Control, List<string>>();
        foreach (var (pseudo, selector) in states)
        {
            toggle(true, pseudo);
            var changed = elements.Select(Snapshot).ToList();
            toggle(false, pseudo);
            for (var index = 0; index < elements.Count; index++)
            {
                var difference = Shown(normal[index], changed[index], index > 0 ? revealed : null, elements[index], selector);
                if (difference.Length == 0)
                {
                    continue;
                }

                if (index == 0)
                {
                    rules.Append(own ? Rule(selector, "{0}", difference) : string.Empty);
                }
                else
                {
                    var descendant = "d" + CssValues.Hash(selector + difference);
                    Add(parts, elements[index], descendant);
                    rules.Append(Rule(selector, "{0} ." + descendant, difference));
                }
            }
        }

        Reveal(rules, parts, revealed);
        foreach (var (part, names) in parts)
        {
            context.AddStateClass(part, string.Join(' ', names), container);
        }

        if (rules.Length == 0)
        {
            return;
        }

        var name = "h" + CssValues.Hash(rules.ToString());
        context.Sheet.AddRule(name, rules.ToString().Replace("{0}", name, StringComparison.Ordinal) + "\n");
        context.AddStateClass(container, name, container);
    }

    /// <summary>
    /// The declarations a state changes on a part, with <c>display:none</c> when the state hides it; a part the state shows
    /// is noted in <paramref name="revealed"/>, which the caller writes while it is hidden at rest (BUTTONS-302).
    /// </summary>
    private static string Shown(Dictionary<string, string> normal, Dictionary<string, string> changed, Dictionary<Control, List<string>>? revealed, Control element, string selector)
    {
        var shown = normal[Display] == changed[Display] ? null : changed[Display];
        if (shown == Visible && revealed is not null)
        {
            Add(revealed, element, selector);
        }

        return Difference(normal, changed) + (shown == "none" && revealed is not null ? "display:none!important;" : string.Empty);
    }

    /// <summary>Hides each part a state shows while the control is in none of the states that show it (BUTTONS-302).</summary>
    private static void Reveal(StringBuilder rules, Dictionary<Control, List<string>> parts, Dictionary<Control, List<string>>? revealed)
    {
        foreach (var (element, selectors) in revealed ?? [])
        {
            var hidden = "." + "{0}" + string.Concat(selectors.Select(selector => ":not(" + selector + ")"));
            var shown = "r" + CssValues.Hash(hidden);
            Add(parts, element, shown);
            rules.Append(hidden).Append(" .").Append(shown).Append("{display:none!important;}");
        }
    }

    private static void Add(Dictionary<Control, List<string>> lists, Control key, string value)
    {
        if (!lists.TryGetValue(key, out var list))
        {
            list = [];
            lists[key] = list;
        }

        list.Add(value);
    }

    private static Action<bool, string> Toggle(Control container) => (on, pseudo) =>
    {
        var classes = (IPseudoClasses)container.Classes;
        if (on)
        {
            classes.Add(pseudo);
        }
        else
        {
            classes.Remove(pseudo);
        }
    };

    private static string Rule(string selector, string target, string difference) =>
        "." + target.Replace("{0}", "{0}" + selector, StringComparison.Ordinal) + "{" + difference + "}";

    /// <summary>
    /// Whether the control's own theme styles its template's parts in a state written on the web (a library card whose
    /// floating actions show while it is pointed at, Aioros.Cosmo's code block), so its parts' looks are registered as
    /// <see cref="RegisterTemplate"/> registers a themed picker's.
    /// </summary>
    public static bool StylesTemplate(TemplatedControl control) =>
        (control.Theme ?? (control.TryFindResource(control.GetType(), control.ActualThemeVariant, out var found) ? found as ControlTheme : null)) is { } theme
        && Flatten(theme.Children).OfType<Style>().Select(style => style.Selector?.ToString() ?? string.Empty)
            .Any(selector => selector.Contains("/template/", StringComparison.Ordinal) && States.Any(state => selector.Contains(state.Pseudo, StringComparison.Ordinal)));

    /// <summary>Whether a style targets this control in the given state (for example <c>:current</c>).</summary>
    public static bool Styles(Control control, string pseudo) => Selectors(control).Any(selector => selector.Contains(pseudo, StringComparison.Ordinal));

    private static bool HasStateStyles(Control control) => HasStateStyles(control, States);

    private static bool HasStateStyles(Control control, (string Pseudo, string Selector)[] states) =>
        Selectors(control).Any(selector => states.Any(state => selector.Contains(state.Pseudo, StringComparison.Ordinal)));

    private static IEnumerable<string> Selectors(Control control)
    {
        var sources = new List<IStyle>();
        for (StyledElement? element = control; element is not null; element = element.Parent as StyledElement)
        {
            sources.AddRange(element.Styles);
        }

        if (Application.Current is { } application)
        {
            sources.AddRange(application.Styles);
        }

        var names = control.Classes.Where(name => !name.StartsWith(':')).Select(name => "." + name).Prepend(control.GetType().Name).ToList();
        return Flatten(sources).OfType<Style>().Select(style => style.Selector?.ToString() ?? string.Empty)
            .Where(selector => names.Any(name => selector.Contains(name + ":", StringComparison.Ordinal)));
    }

    private static IEnumerable<IStyle> Flatten(IEnumerable<IStyle> styles) =>
        styles.SelectMany(style => style is Styles nested ? Flatten(nested) : [style]);

    /// <summary>The CSS of the control's look that a state may change, read without its animations.</summary>
    public static Dictionary<string, string> Snapshot(Control control)
    {
        var transform = Base(control, Visual.RenderTransformProperty);
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["opacity"] = CssValues.Num(Base(control, Visual.OpacityProperty)),
            ["transform"] = transform is null ? "none" : CssValues.Transform(transform),
            ["filter"] = EffectStyles.Filter(Base(control, Visual.EffectProperty)) ?? "none",
        };
        var background = control switch
        {
            Border => Base(control, Border.BackgroundProperty),
            Panel => Base(control, Panel.BackgroundProperty),
            TemplatedControl => Base(control, TemplatedControl.BackgroundProperty),
            TextBlock => Base(control, TextBlock.BackgroundProperty),
            global::Avalonia.Controls.Shapes.Shape shape when Writers.ShapeWriters.FillsBox(shape) => Base(control, global::Avalonia.Controls.Shapes.Shape.FillProperty),
            _ => (IBrush?)null,
        };
        values["background"] = CssValues.Paint(background) ?? "transparent";
        values[Display] = Base(control, Visual.IsVisibleProperty) ? Visible : "none";
        if (control is Border border)
        {
            Edged(border, values);
        }

        if (control is global::Avalonia.Controls.Shapes.Shape box && Writers.ShapeWriters.FillsBox(box))
        {
            values["border"] = box.StrokeThickness > 0 && CssValues.Brush(Base(box, global::Avalonia.Controls.Shapes.Shape.StrokeProperty)) is { } stroke ? $"{CssValues.Px(box.StrokeThickness)} solid {stroke}" : "none";
        }

        if (control is TextBlock or Icon or TemplatedControl)
        {
            values["color"] = CssValues.Brush(Base(control, TextElement.ForegroundProperty)) ?? "inherit";
        }

        if (control is TextBlock or TemplatedControl)
        {
            values["font-weight"] = ((int)Base(control, TextElement.FontWeightProperty)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return values;
    }

    private static void Edged(Border border, Dictionary<string, string> values)
    {
        values["border-color"] = CssValues.Brush(Base(border, Border.BorderBrushProperty)) ?? "transparent";
        var thickness = Base(border, Border.BorderThicknessProperty);
        values["border-width"] = thickness == default ? "0px" : BoxStyles.Rounded(thickness);
        values["border-style"] = thickness == default ? "none" : "solid";
        var shadow = Base(border, Border.BoxShadowProperty);
        values["box-shadow"] = shadow.Count == 0 ? "none" : BoxStyles.Shadow(shadow);
        if (SeeThroughEdges.HalfInset(Base(border, Border.BackgroundProperty), Base(border, Border.BorderBrushProperty), thickness).Length > 0)
        {
            values["outline-color"] = CssValues.Brush(Base(border, Border.BackgroundProperty)) ?? "transparent";
        }
    }

    private static T Base<T>(AvaloniaObject owner, StyledProperty<T> property) =>
        owner.GetBaseValue(property) is T value ? value : owner.GetValue(property);

    /// <summary>The declarations a state's look changes, each <c>!important</c> over the element's own class.</summary>
    public static string Difference(Dictionary<string, string> normal, Dictionary<string, string> changed)
    {
        var css = new StringBuilder();
        foreach (var property in (string[])["background", "border", "border-width", "border-style", "border-color", "color", "font-weight", "opacity", "transform", "box-shadow", "filter", "outline-color"])
        {
            if (changed.TryGetValue(property, out var value) && normal.GetValueOrDefault(property) != value)
            {
                css.Append(property).Append(':').Append(value).Append("!important;");
            }
        }

        return css.ToString();
    }
}

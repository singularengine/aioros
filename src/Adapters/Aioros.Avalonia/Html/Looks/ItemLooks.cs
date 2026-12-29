using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

internal static class ItemLooks
{
    public const string Checked = ":has(>input:checked)";

    public const string Marked = ".sel";

    private const string Hover = ":pointerover";

    private const string Pressed = ":pressed";

    private const string Selected = ":selected";

    private const string Focused = ":focus-visible";

    private const string Disabled = ":disabled";

    private const string Padding = "padding";

    private static readonly string[] Toggled = [Hover, Pressed, Selected, Focused, Disabled];

    public static string Class(HtmlContext context, TemplatedControl item, Control part, Control text, string selected, bool hoverOnPart = false)
    {
        string[][] states = [[], [Hover], [Hover, Pressed], [Selected], [Selected, Hover], [Selected, Hover, Pressed], [Focused], [Selected, Focused], [Disabled]];
        var still = Still(item);
        List<Dictionary<string, string>> looks;
        try
        {
            looks = [.. states.Select(state => Paint(item, part, text, state, hoverOnPart))];
        }
        finally
        {
            still.ForEach(release => release?.Dispose());
        }

        var edge = Widths(looks);
        Paddings(looks);
        var shadowed = looks.Any(look => look.ContainsKey("box-shadow"));
        var css = looks.Select(look => string.Concat(look.Where(entry => entry.Key != "box-shadow" || shadowed).Select(entry => $"{entry.Key}:{entry.Value};"))
            + (shadowed && !look.ContainsKey("box-shadow") ? "box-shadow:none;" : string.Empty)).ToList();
        var (normal, hover, pressed, chosen, chosenHover, chosenPressed) = (css[0], css[1], css[2], css[3], css[4], css[5]);
        var focus = css[6] == normal ? string.Empty : $"|:focus-visible{{{css[6]}outline:none;}}";
        focus += css[7] == chosen ? string.Empty : $"|{selected}:focus-visible{{{css[7]}outline:none;}}";
        var disabled = css[8] == normal ? string.Empty : string.Concat(new[] { string.Empty, ":hover", ":active" }.Select(state => $"|:has(>input:disabled){state}{{{css[8]}}}"));
        var rules = $"{{{normal}{edge}}}|:hover{{{hover}}}|:active{{{pressed}}}|{selected}{{{chosen}}}|{selected}:hover{{{chosenHover}}}|{selected}:active{{{chosenPressed}}}{focus}{disabled}";
        var name = "it" + CssValues.Hash(rules);
        context.Sheet.AddRule(name, string.Concat(rules.Split('|').Select(rule => "." + name + rule)) + "\n");
        return name;
    }

    /// <summary>
    /// The selected tab's pipe (its template's <c>PART_SelectedPipe</c>) as the declarations of an absolute <c>::after</c>,
    /// placed from the part's alignment, size and margins within its parent's place in the item, as Avalonia arranges it, measured from inside the border the tab's element takes from its layout root (where an absolute box starts)
    /// (Fluent's inside the tab's padding, Aioros.Cosmo's line tabs below or beside it); empty when the part does not show
    /// while the tab is selected (no fill, hidden, or transparent, read with its transitions held so none is caught midway).
    /// </summary>
    public static string Pipe(Control item)
    {
        if (Part<Border>(item, "PART_SelectedPipe") is not { } pipe || pipe.GetVisualParent() is not Visual parent)
        {
            return string.Empty;
        }

        var classes = (IPseudoClasses)item.Classes;
        var selected = item.Classes.Contains(Selected);
        var held = pipe.SetValue(Animatable.TransitionsProperty, null, global::Avalonia.Data.BindingPriority.Animation);
        classes.Set(Selected, true);
        var (shown, fill, opacity) = (pipe.IsVisible && pipe.Opacity > 0, CssValues.Brush(pipe.Background), pipe.Opacity);
        var (width, height, margin, across, along, radius) = (pipe.Width, pipe.Height, pipe.Margin, pipe.HorizontalAlignment, pipe.VerticalAlignment, pipe.CornerRadius);
        classes.Set(Selected, selected);
        held?.Dispose();
        if (!shown || fill is null)
        {
            return string.Empty;
        }

        if (!item.IsArrangeValid)
        {
            item.Measure(Size.Infinity);
            item.Arrange(new Rect(item.DesiredSize));
        }

        var origin = parent.TranslatePoint(default, item) ?? default;
        var frame = Part<Border>(item, "PART_LayoutRoot")?.BorderThickness ?? default;
        var inside = new Thickness(origin.X - frame.Left, origin.Y - frame.Top, item.Bounds.Width - origin.X - parent.Bounds.Width - frame.Right, item.Bounds.Height - origin.Y - parent.Bounds.Height - frame.Bottom);
        var style = new StringBuilder();
        Axis(style, ("left", "right", "width"), (int)across, width, inside.Left + margin.Left, inside.Right + margin.Right);
        Axis(style, ("top", "bottom", "height"), (int)along, double.IsNaN(height) && along != VerticalAlignment.Stretch ? 2 : height, inside.Top + margin.Top, inside.Bottom + margin.Bottom);
        style.Append(CultureInfo.InvariantCulture, $"border-radius:{CssValues.Px(radius.TopLeft)};background:{fill};");
        style.Append(opacity < 1 ? $"opacity:{CssValues.Num(opacity)};" : string.Empty);
        return style.ToString();
    }

    /// <summary>
    /// One axis of the pipe, from its alignment on that axis (stretch, start, centre, end, as Avalonia's alignments number
    /// them): both edges when it stretches with its size unset, both edges and auto margins around its size when it is
    /// centred (Fluent's left and right tab strips centre a 24 px pipe beside the header), else its size from the edge it is
    /// aligned to.
    /// </summary>
    private static void Axis(StringBuilder style, (string Start, string End, string Size) names, int alignment, double length, double before, double after)
    {
        var (start, end, size) = names;
        if (alignment == 0 && double.IsNaN(length))
        {
            style.Append(CultureInfo.InvariantCulture, $"{start}:{CssValues.Px(before)};{end}:{CssValues.Px(after)};");
            return;
        }

        style.Append(alignment switch
        {
            2 => $"{start}:{CssValues.Px(before)};{end}:{CssValues.Px(after)};margin-{start}:auto;margin-{end}:auto;",
            3 => $"{end}:{CssValues.Px(after)};",
            _ => $"{start}:{CssValues.Px(before)};",
        });
        style.Append(double.IsNaN(length) ? string.Empty : $"{size}:{CssValues.Px(length)};");
    }

    /// <summary>
    /// A selector of an element at a place in its parent's flow, and of the control a menu or flyout wrapper holds there (<see cref="Writers.AttachedWriters"/>):
    /// the wrappers take no box (<c>display:contents</c>), so the control is the flex item a rule for that place means
    /// (Sow's tree row whose template has a <c>ContextFlyout</c>, stretched as Fluent's header presenter stretches it).
    /// </summary>
    public static string Through(string selector) =>
        $"{selector},{selector}:is(.ctx,.hv)>:first-child,{selector}:is(.ctx,.hv)>:is(.ctx,.hv):first-child>:first-child";

    /// <summary>An item's text on one line, clipped at its content box, when its presenter shows its content as a text that does not wrap (<see cref="OneLineTexts"/>).</summary>
    public static string OneLine(ContentControl item) => OneLineTexts.Of(item);

    /// <summary>The clip of an item's own box (<see cref="Clipping"/>), unless its one line of text already clips it, at its content box, the tighter of the two (BUTTONS-344).</summary>
    public static string Clip(ContentControl item) => OneLineTexts.Writes(item) ? string.Empty : Clipping.Box(item);

    public static T? Part<T>(Control control, string name)
        where T : Control =>
        global::Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(control).OfType<T>().FirstOrDefault(part => part.Name == name);

    public static string? Resource(Control control, string key) =>
        control.TryFindResource(key, control.ActualThemeVariant, out var value)
            ? value switch
            {
                IBrush brush => CssValues.Brush(brush),
                Color color => CssValues.Color(color),
                _ => null,
            }
            : null;

    /// <summary>
    /// Keeps a border width only where the states' widths differ (a <c>:selected</c> style giving the presenter a left
    /// bar): each state's rule then writes its own width, solid, so the rest look has none and the selected one has its bar.
    /// A width every state shares is returned instead, for the rest look to write after its own declarations, solid and
    /// transparent unless a look paints it, since it takes room in the item's row as it does in Avalonia's border (Fluent's
    /// tree item's 1 px, NAVIGATION-146).
    /// </summary>
    private static string Widths(List<Dictionary<string, string>> looks)
    {
        var widths = looks.Select(static look => look.GetValueOrDefault(Width) ?? "0px 0px 0px 0px").ToList();
        var shared = widths.Distinct(StringComparer.Ordinal).Count() == 1;
        foreach (var look in looks)
        {
            if (shared)
            {
                look.Remove(Width);
                continue;
            }

            look.TryAdd(Width, "0px 0px 0px 0px");
            look["border-style"] = "solid";
            look.TryAdd("border-color", "transparent");
        }

        return shared && widths[0] != "0px 0px 0px 0px"
            ? $"{Width}:{widths[0]};border-style:solid;" + (looks[0].ContainsKey("border-color") ? string.Empty : "border-color:transparent;")
            : string.Empty;
    }

    private const string Width = "border-width";

    /// <summary>The border of the item's part with the item in none of its states, as every item's class writes it at rest.</summary>
    public static Thickness RestBorder(TemplatedControl item, Control part)
    {
        var classes = (IPseudoClasses)item.Classes;
        var before = Toggled.Where(item.Classes.Contains).ToList();
        before.ForEach(state => classes.Remove(state));
        var thickness = part switch
        {
            Border frame => frame.BorderThickness,
            ContentPresenter presenter => presenter.BorderThickness,
            _ => default,
        };
        before.ForEach(classes.Add);
        return thickness;
    }

    /// <summary>
    /// The value a state-dependent property of the item has at rest, read with its states and its transitions taken off, so a
    /// selected item does not write its selected padding as every item's (ITEMS-302).
    /// </summary>
    public static T AtRest<T>(TemplatedControl item, Func<T> read)
    {
        var classes = (IPseudoClasses)item.Classes;
        var before = Toggled.Where(item.Classes.Contains).ToList();
        var still = Still(item);
        try
        {
            before.ForEach(state => classes.Remove(state));
            return read();
        }
        finally
        {
            before.ForEach(classes.Add);
            still.ForEach(release => release?.Dispose());
        }
    }

    /// <summary>Holds the transitions of the item and its parts, so a state's look is read at its value rather than where a transition starts from (ITEMS-302).</summary>
    private static List<IDisposable?> Still(Control item) =>
        [.. item.GetVisualDescendants().Prepend(item).OfType<Animatable>()
            .Where(visual => visual.Transitions is not null)
            .Select(visual => visual.SetValue(Animatable.TransitionsProperty, null, global::Avalonia.Data.BindingPriority.Animation))];

    /// <summary>Keeps the item's padding in the looks only when a state changes it.</summary>
    private static void Paddings(List<Dictionary<string, string>> looks)
    {
        if (looks.All(look => look.GetValueOrDefault(Padding) == looks[0].GetValueOrDefault(Padding)))
        {
            looks.ForEach(look => look.Remove(Padding));
        }
    }

    private static Dictionary<string, string> Paint(TemplatedControl item, Control part, Control text, string[] states, bool hoverOnPart)
    {
        var classes = (IPseudoClasses)item.Classes;
        var partClasses = (IPseudoClasses)part.Classes;
        var before = Toggled.Where(item.Classes.Contains).ToList();
        foreach (var state in Toggled)
        {
            classes.Remove(state);
        }

        foreach (var state in states)
        {
            (hoverOnPart && state == Hover ? partClasses : classes).Add(state);
        }

        var css = Css(part, text);
        css[Padding] = BoxStyles.Edges(item.Padding);
        foreach (var state in states)
        {
            (hoverOnPart && state == Hover ? partClasses : classes).Remove(state);
        }

        foreach (var state in before)
        {
            classes.Add(state);
        }

        return css;
    }

    private static Dictionary<string, string> Css(Control part, Control text)
    {
        var (background, border, thickness, shadow) = part switch
        {
            Border frame => (frame.Background, frame.BorderBrush, frame.BorderThickness, frame.BoxShadow),
            ContentPresenter presenter => (presenter.Background, presenter.BorderBrush, presenter.BorderThickness, presenter.BoxShadow),
            Panel panel => (panel.Background, null, default(Thickness), default(BoxShadows)),
            _ => (null, null, default(Thickness), default(BoxShadows)),
        };
        var css = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["background"] = CssValues.Brush(background) ?? "transparent",
        };
        if (CssValues.Brush(text.GetValue(TextElement.ForegroundProperty)) is { } color)
        {
            css["color"] = color;
        }

        if (thickness != default)
        {
            css["border-color"] = CssValues.Brush(border) ?? "transparent";
            css[Width] = BoxStyles.Edges(thickness);
        }

        if (shadow.Count > 0)
        {
            css["box-shadow"] = BoxStyles.Shadow(shadow);
        }

        return css;
    }
}

using Aioros.Markup;
using System.Globalization;
using System.Text;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html.Looks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// An expander whose control theme is not Fluent's, written through its template as a <c>&lt;details&gt;</c>: its
/// <c>&lt;summary&gt;</c> takes the look and states of the template's header toggle (<c>ExpanderHeader</c>) and holds
/// the toggle's own template parts (the header, a trailing chevron), each part's look under <c>:checked</c> applied
/// while the details are open; a toggle whose template is a panel (Aioros.Cosmo's collapsible, a ghost toggle beside
/// the header) holds that panel filling it, each of its named parts taking its look under the toggle's states while the
/// summary is in them; a toggle's own height is its summary's. The content follows with its presenter's box, below the spacing of a stack panel holding the toggle.
/// </summary>
internal static class ExpanderWriters
{
    /// <summary>
    /// The header toggle of an expander, when its template root is a named border or a panel; or null. Fluent's own
    /// theme expanding down is written through its template as any other (NAVIGATION-129): its header 48 px tall at
    /// least, the chevron at its end turned half a turn while open, the content in its bordered box below; the other
    /// directions keep the summary with a leading chevron.
    /// </summary>
    public static ToggleButton? Header(Expander expander)
    {
        if ((Fluent(expander) && expander.ExpandDirection != ExpandDirection.Down) || ItemLooks.Part<ToggleButton>(expander, "ExpanderHeader") is not { } toggle)
        {
            return null;
        }

        ThemeLooks.ExpandTemplates(toggle);
        return toggle.GetVisualChildren().FirstOrDefault() is Border { Name.Length: > 0 } or Panel ? toggle : null;
    }

    /// <summary>The <c>name</c> attribute of an expander inside an exclusive panel or list (<see cref="Web.ExclusiveProperty"/>), or nothing.</summary>
    public static string Group(HtmlContext context, Expander expander)
    {
        if (expander.GetVisualAncestors().OfType<Control>().FirstOrDefault(Web.GetExclusive) is not { } group)
        {
            return string.Empty;
        }

        if (!context.Groups.TryGetValue(group, out var name))
        {
            context.Groups[group] = name = "x" + (context.Groups.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return $" name=\"{name}\"";
    }

    /// <summary>
    /// The class of an expander whose <c>ContentTransition</c> is a <c>CrossFade</c>: its content fades in and out over the
    /// fade's duration and easings, at its full height from the start as Avalonia's cross fade shows it, in place of the
    /// default slide of the content's block size; nothing for another transition.
    /// </summary>
    public static string Fade(HtmlContext context, Expander expander)
    {
        if (expander.ContentTransition is not global::Avalonia.Animation.CrossFade fade)
        {
            return string.Empty;
        }

        var duration = CssValues.Ms(fade.Duration);
        var name = "xf" + CssValues.Hash(duration + CssValues.Ease(fade.FadeInEasing) + CssValues.Ease(fade.FadeOutEasing));
        context.Sheet.AddRule(name, $".{name}::details-content{{block-size:auto;opacity:0;transition:opacity {duration} {CssValues.Ease(fade.FadeOutEasing)},content-visibility {duration} allow-discrete}}"
            + $".{name}[open]::details-content{{opacity:1;transition:opacity {duration} {CssValues.Ease(fade.FadeInEasing)},content-visibility {duration} allow-discrete}}"
            + $"@starting-style{{.{name}[open]::details-content{{opacity:0}}}}\n");
        return " " + name;
    }

    public static void WriteThemed(HtmlContext context, Expander expander, ToggleButton toggle, StringBuilder style)
    {
        var top = (Control)toggle.GetVisualChildren().First();
        var look = top is Border { Name: { } name } ? ThemeLooks.Of(toggle, name, ThemeLooks.PressStates) : Look.None;
        var summary = new StringBuilder();
        BoxStyles.Font(summary, toggle.FontSize, toggle.FontWeight, Equals(toggle.Foreground, expander.Foreground) ? null : toggle.Foreground);
        summary.Append(Fluent(expander) ? Unrounded(look.Css) : look.Css);
        summary.Append(top is Border ? "display:block;" : "display:flex;flex-direction:column;");
        summary.Append(double.IsNaN(toggle.Height) ? string.Empty : $"height:{CssValues.Px(toggle.Height)};");
        summary.Append(top is Border && toggle.MinHeight > 0 ? $"display:grid;min-height:{CssValues.Px(toggle.MinHeight)};" : string.Empty);
        summary.Append(Fits(toggle.HorizontalAlignment));
        var held = style.ToString().Contains("max-height:", StringComparison.Ordinal);
        context.Plan.Literal($"<details class=\"{context.Classes(expander, "c", style)}{Fade(context, expander)}{Slotted(context, expander, held)}\"");
        Open(context, expander);
        context.Plan.Literal($"{Marks(context, expander)}><summary class=\"{context.Sheet.Class(CssValues.Join(context.Sheet.States(look), FluentCorners(context, expander)), summary)}\">");
        OpenLooks(context, expander, toggle);
        FluentLooks(context, expander, toggle);
        using var rested = Rested(expander, toggle);
        if (top is Border root)
        {
            if (root.Child is { } parts)
            {
                context.Write(parts, ParentKind.Row);
            }
        }
        else
        {
            PartLooks(context, expander, toggle, top);
            context.Write(top, ParentKind.Single);
        }

        context.Plan.Literal("</summary>");
        WriteField(context, expander);
        WriteContent(context, expander, toggle.GetVisualParent() is StackPanel { Spacing: > 0 } stack ? stack.Spacing : 0);
        context.Plan.Literal("</details>");
    }

    /// <summary>
    /// The class of a Fluent expander whose height its own length, limit or stretch, or its parent's room (<paramref name="held"/>,
    /// a maximum on its box), gives rather than its content: the
    /// template's dock panel gives the content's border what the header leaves, and Avalonia's <c>Layoutable.ArrangeCore</c>
    /// arranges that stretched border at least as tall as its <c>MinHeight</c>, centered over its slot, so a header that
    /// takes the whole height leaves it centered over the header's lower half (NAVIGATION-161): the open details' content is a
    /// column filling what the summary leaves, centering the content's box over it, unclipped; nothing for another expander,
    /// whose content keeps the default slide.
    /// </summary>
    private static string Slotted(HtmlContext context, Expander expander, bool held)
    {
        var pinned = !double.IsNaN(expander.Height) || double.IsFinite(expander.MaxHeight) || expander.VerticalAlignment == VerticalAlignment.Stretch || held
            || Plans.LocalBindings.IsBound(expander, Layoutable.HeightProperty) || Plans.LocalBindings.IsBound(expander, Layoutable.MaxHeightProperty);
        if (!pinned || !Fluent(expander) || expander.ExpandDirection != ExpandDirection.Down)
        {
            return string.Empty;
        }

        context.Sheet.AddRule("xh", ".xh[open]::details-content{display:flex;flex-direction:column;justify-content:center;flex:1 1 0%;min-height:0;overflow:visible}.xh>:not(summary){flex:1 0 auto}\n");
        return " xh";
    }

    /// <summary>The look each named part of a toggle's panel takes under the toggle's states (a ghost button's fill), written for the summary in those states.</summary>
    private static void PartLooks(HtmlContext context, Expander expander, ToggleButton toggle, Control panel)
    {
        foreach (var part in panel.GetVisualDescendants().OfType<Control>().Where(part => part.Name is { Length: > 0 } && ReferenceEquals(part.TemplatedParent, toggle)))
        {
            var look = ThemeLooks.Of(toggle, part.Name!, ThemeLooks.PressStates);
            if (look.States.Count == 0)
            {
                continue;
            }

            var rules = string.Concat(look.States.Select(state => $":{state.Selector} .|{{{state.Rule.Replace(";", "!important;", StringComparison.Ordinal)}}}"));
            var name = "xp" + CssValues.Hash(rules);
            context.Sheet.AddRule(name, string.Concat(look.States.Select(state => $"details>summary:{state.Selector} .{name}{{{state.Rule.Replace(";", "!important;", StringComparison.Ordinal)}}}")) + "\n");
            context.AddStateClass(part, name, expander);
        }
    }

    /// <summary>Whether the expander wears Fluent's own theme, whose template draws its fill on the content's box rather than on the expander.</summary>
    public static bool Fluent(Expander expander) => ThemeLooks.FromFluent(expander, typeof(Expander));

    /// <summary>
    /// What Fluent's template changes as the expander opens, which its styles key on the toggle's tag rather than its
    /// <c>:checked</c>: the chevron turned half a turn in 62.5 ms, and (<see cref="FluentCorners"/>) the header's corners,
    /// all of the expander's while closed and the top ones while open. The chevron rests where Fluent's animations end
    /// (<c>FillMode="Both"</c>: 0° closed, 180° open), whatever angle its box was written at: a restyle on the engine's still
    /// clock (a container query traced while a post is answered) restarts the closed one at its first frame, 180°.
    /// </summary>
    private static void FluentLooks(HtmlContext context, Expander expander, ToggleButton toggle)
    {
        if (!Fluent(expander))
        {
            return;
        }

        if (toggle.GetVisualDescendants().OfType<Control>().FirstOrDefault(part => part.Name == "ExpandCollapseChevron") is { } chevron)
        {
            context.Sheet.AddRule("xfc", "details>summary .xfc{transition:transform 62.5ms;transform:none}details[open]>summary .xfc{transform:rotate(180deg)}\n");
            context.AddStateClass(chevron, "xfc", expander);
        }
    }

    /// <summary>
    /// Holds the chevron of Fluent's header at rest while the summary is written, as its turn is the open state's alone
    /// (<see cref="FluentLooks"/>, ENGINE-971): the rotation its template sets may be left at any angle while the page is
    /// written (a turn restarted at its first frame), which left a closed chevron upside down in its own class, different
    /// from one built afresh (a hidden tab's).
    /// </summary>
    private static IDisposable? Rested(Expander expander, ToggleButton toggle) =>
        Fluent(expander) && toggle.GetVisualDescendants().OfType<Control>().FirstOrDefault(part => part.Name == "ExpandCollapseChevron") is { } chevron
            ? chevron.SetValue(Visual.RenderTransformProperty, null, global::Avalonia.Data.BindingPriority.Animation)
            : null;

    /// <summary>A look without its corners, which Fluent's header takes from the expander's state (<see cref="FluentCorners"/>) rather than its toggle's.</summary>
    private static string Unrounded(string css) =>
        string.Concat(css.Split(';', StringSplitOptions.RemoveEmptyEntries).Where(static declaration => !declaration.StartsWith("border-radius:", StringComparison.Ordinal)).Select(static declaration => declaration + ";"));

    private static string? FluentCorners(HtmlContext context, Expander expander)
    {
        if (!Fluent(expander))
        {
            return null;
        }

        var corners = expander.CornerRadius;
        var name = "xf" + CssValues.Hash(BoxStyles.Corners(corners));
        context.Sheet.AddRule(name, $"details:not([open])>summary.{name}{{border-radius:{BoxStyles.Corners(corners)}}}details[open]>summary.{name}{{border-radius:{BoxStyles.Corners(new CornerRadius(corners.TopLeft, corners.TopRight, 0, 0))}}}\n");
        return name;
    }

    public static void Open(HtmlContext context, Expander expander) => WhileExpanded(context, expander, " open");

    /// <summary>The mark of an expander whose <c>IsExpanded</c> is bound two way: the browser's toggle is posted as a change.</summary>
    /// <summary>An expander's group and how its state is kept: following a panel's flag in the browser, or posted when bound two way.</summary>
    public static string Marks(HtmlContext context, Expander expander) =>
        Group(context, expander) + (context.Flags.Follows(expander) is { Length: > 0 } follows ? follows : Change(expander));

    public static string Change(Expander expander) => Posted(expander) ? " data-change" : string.Empty;

    /// <summary>
    /// Writes, right after the summary of an expander whose <c>IsExpanded</c> is bound two way, the hidden check box that
    /// posts it, checked while it is expanded (read from the model by the plan); the framework's script checks it as the
    /// details toggle and posts it as a change, as a bound flag's (ENGINE-259).
    /// </summary>
    public static void WriteField(HtmlContext context, Expander expander)
    {
        if (!Posted(expander))
        {
            return;
        }

        context.Plan.Literal("<input type=\"checkbox\" hidden name=\"f");
        context.Field(expander);
        context.Plan.Literal("\"");
        WhileExpanded(context, expander, " checked");
        context.Plan.Literal(">");
    }

    /// <summary>Gives an expander whose <c>IsExpanded</c> is posted the value a post carries: expanded while its check box is posted.</summary>
    public static void Bind(Expander expander, string? value)
    {
        if (Posted(expander))
        {
            expander.SetCurrentValue(Expander.IsExpandedProperty, value is not null);
        }
    }

    private static bool Posted(Expander expander) =>
        Plans.LocalBindings.Of(expander, Expander.IsExpandedProperty) is { } binding && Plans.BindingModes.WritesToSource(binding);

    private static void WhileExpanded(HtmlContext context, Expander expander, string text)
    {
        var negated = NegatedStates.Write(context, expander, Expander.IsExpandedProperty, text);
        if (!negated && context.Plan.Planning && context.Plan.BoundPath(expander, Expander.IsExpandedProperty) is { } open)
        {
            context.Plan.Add(new Runtime.Rendering.ConditionNode(Plans.PropertyPaths.Getter(open), [new Runtime.Rendering.LiteralNode(text)]) { Source = Runtime.Rendering.SlotSpec.Bound(open) });
        }
        else if (!negated && expander.IsExpanded)
        {
            context.Plan.Literal(text);
        }
    }

    /// <summary>
    /// A summary only as wide as its toggle when the toggle is aligned rather than stretched (Radix's <c>w-fit</c>
    /// trigger), placed at the toggle's side.
    /// </summary>
    private static string Fits(HorizontalAlignment alignment) => alignment switch
    {
        HorizontalAlignment.Left => "width:fit-content;",
        HorizontalAlignment.Center => "width:fit-content;margin-inline:auto;",
        HorizontalAlignment.Right => "width:fit-content;margin-left:auto;",
        _ => string.Empty,
    };

    /// <summary>
    /// The content's box: the presenter's own margin (after the template's spacing above it), border, padding and line
    /// height, as the trace's open step draws its left line 7 px in.
    /// </summary>
    private static void WriteContent(HtmlContext context, Expander expander, double gap)
    {
        var presenter = expander.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault(part => part.Name == "PART_ContentPresenter" && ReferenceEquals(part.TemplatedParent, expander));
        var margin = presenter?.Margin ?? default;
        var box = new StringBuilder();
        if (margin != default)
        {
            box.Append(CssValues.Margin(new Thickness(margin.Left, margin.Top + gap, margin.Right, margin.Bottom)));
        }
        else if (gap > 0)
        {
            box.Append(CultureInfo.InvariantCulture, $"margin-top:{CssValues.Px(gap)};");
        }

        if (presenter?.GetVisualParent() is Border { Name: "ExpanderContent" } content && Fluent(expander))
        {
            var corners = expander.CornerRadius;
            BoxStyles.Fill(box, content.Background, content.BorderBrush, content.BorderThickness, new CornerRadius(0, 0, corners.BottomRight, corners.BottomLeft), content.Padding);
            box.Append(content.MinHeight > 0 ? $"min-height:{CssValues.Px(content.MinHeight)};box-sizing:border-box;" : string.Empty);
        }

        if (presenter is not null)
        {
            BoxStyles.Fill(box, null, presenter.BorderBrush, presenter.BorderThickness, default, presenter.Padding, resetBorder: false);
            box.Append(presenter.GetValue(TextBlock.LineHeightProperty) is var line and > 0 ? $"line-height:{CssValues.Px(line)};" : string.Empty);
        }

        box.Append(presenter is null ? string.Empty : Across(context, presenter));
        context.Plan.Literal($"<div class=\"{context.Sheet.Class("c", box)}\">");
        if (presenter?.Child is { } shown)
        {
            context.Write(shown, ParentKind.Single);
        }
        else
        {
            context.Content(expander.Content);
        }

        context.Plan.Literal("</div>");
    }

    /// <summary>
    /// Where the content presenter places its content across the content's box: at its own width, never wider than the
    /// box, where its <c>HorizontalContentAlignment</c> says, stretched otherwise (<c>ContentPresenter.ArrangeOverride</c>);
    /// down the box, the content's place is its presenter's <c>VerticalContentAlignment</c> (<see cref="ParentKind.Single"/>).
    /// </summary>
    private static string Across(HtmlContext context, ContentPresenter presenter)
    {
        var across = presenter.HorizontalContentAlignment switch
        {
            HorizontalAlignment.Left => "flex-start",
            HorizontalAlignment.Center => "safe center",
            HorizontalAlignment.Right => "safe flex-end",
            _ => null,
        };
        context.Sheet.Align(across is null ? null : presenter.Child);
        return across is null ? string.Empty : $"align-items:{across};";
    }

    /// <summary>
    /// The look each of the toggle's parts takes under <c>:checked</c> (a chevron turned), written for the open details: a
    /// part's settled transform, so a transition moving it is read at its end.
    /// </summary>
    private static void OpenLooks(HtmlContext context, Expander expander, ToggleButton toggle)
    {
        var parts = toggle.GetVisualDescendants().OfType<Control>().ToList();
        var classes = (IPseudoClasses)toggle.Classes;
        var was = toggle.Classes.Contains(":checked");
        classes.Remove(":checked");
        var closed = parts.Select(Transform).ToList();
        classes.Add(":checked");
        var opened = parts.Select(Transform).ToList();
        classes.Set(":checked", was);
        for (var index = 0; index < parts.Count; index++)
        {
            if (closed[index] == opened[index])
            {
                continue;
            }

            var name = "xo" + CssValues.Hash(closed[index] + "|" + opened[index]);
            context.Sheet.AddRule(name, $"details:not([open])>summary .{name}{{transform:{closed[index]}}}details[open]>summary .{name}{{transform:{opened[index]}}}\n");
            context.AddStateClass(parts[index], name, expander);
        }
    }

    private static string Transform(Control part) =>
        SettledValues.Of(part, Visual.RenderTransformProperty) is { Value.IsIdentity: false } transform ? CssValues.Transform(transform) : "none";
}

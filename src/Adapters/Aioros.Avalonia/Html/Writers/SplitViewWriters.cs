using System.Globalization;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Markup;
using Aioros.Runtime.Rendering;
using Aioros.Avalonia.Html.Variants;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A split view as Avalonia's template lays it out above its breakpoint (<c>a:Web.CollapseBelow</c>), a drawer below it
/// (NAVIGATION-01): its pane open or closed in its display mode, on its side (NAVIGATION-111, NAVIGATION-117). The pane's state is a
/// hidden check box before it, checked while open (read from the model by the plan when <c>IsPaneOpen</c> is bound), whose
/// label is the light-dismiss layer of an overlay mode: a click outside the open pane unchecks it, closing the pane as
/// Avalonia's pointer released outside does, and posts it as a change when the state is bound two way (NAVIGATION-112,
/// NAVIGATION-113); the label is marked <c>data-aioros-dismiss</c>, so the script closes the pane on an Escape from inside it
/// as Avalonia's key handling does (NAVIGATION-116).
/// </summary>
internal static class SplitViewWriters
{
    public static void Write(HtmlContext context, SplitView split, ParentKind parent)
    {
        var id = Web.GetId(split) ?? "pane";
        var breakpoint = Web.GetCollapseBelow(split);
        var background = CssValues.Brush(split.PaneBackground) ?? "transparent";
        var pane = "pv" + CssValues.Hash($"{breakpoint}|{background}");
        context.Sheet.AddRule(pane, CompositeWriters.PaneCss(pane, Length, breakpoint, background));
        var placement = split.PanePlacement;
        var dismiss = split.UseLightDismissOverlayMode ? ThemeResources.Css(split, "SplitViewLightDismissOverlayBackground", "transparent") : "transparent";
        var key = string.Create(CultureInfo.InvariantCulture, $"{pane}|{split.CompactPaneLength}|{placement}|{dismiss}");
        var state = "ps" + CssValues.Hash(key);
        context.Sheet.AddRule(state, $".{state}{{display:none}}\n");
        var style = context.Box(split, parent);
        style.Append(placement switch
        {
            SplitViewPanePlacement.Right => "display:flex;flex-direction:row-reverse;",
            SplitViewPanePlacement.Top => "display:flex;flex-direction:column;",
            SplitViewPanePlacement.Bottom => "display:flex;flex-direction:column-reverse;",
            _ => "display:flex;flex-direction:row;",
        });
        style.Append(Overlays(split) ? "position:relative;" : string.Empty);
        style.Append(CultureInfo.InvariantCulture, $"--aioros-pane:{CssValues.Px(split.OpenPaneLength)};");
        style.Append(Nested(state, StateCss(state, pane, split, breakpoint, dismiss)));
        context.Plan.Literal($"<div class=\"{context.Classes(split, null, style)}\"><label class=\"{state}\"{(MayOverlay(split) ? " data-aioros-dismiss" : string.Empty)}{(Posted(split) ? " data-change" : string.Empty)}><input type=\"checkbox\" hidden");
        if (Posted(split))
        {
            context.Plan.Literal(" name=\"f");
            context.Field(split);
            context.Plan.Literal("\"");
        }

        WhileOpen(context, split, " checked");
        context.Plan.Literal($"></label><aside popover id=\"{CssValues.Encode(id)}\" class=\"{pane}\">");
        if (split.Pane is Control content)
        {
            context.Write(content, ParentKind.Single);
        }

        context.Plan.Literal($"</aside><div class=\"c\" style=\"flex:1 1 0;min-width:0{(MayOverlay(split) ? ";isolation:isolate" : string.Empty)}\">");
        if (split.Content is Control main)
        {
            context.Write(main, ParentKind.Single);
        }

        context.Plan.Literal("</div></div>");
    }

    /// <summary>
    /// The open pane's length, the split view's <c>--aioros-pane</c>: part of the split view's own look, so a container
    /// query's setter on <c>OpenPaneLength</c> is written under its <c>@container</c> as any look is (NAVIGATION-147).
    /// </summary>
    private const string Length = "var(--aioros-pane)";

    /// <summary>Whether the pane opens over the content, closed by a click outside it.</summary>
    public static bool Overlays(SplitView split) => split.DisplayMode is SplitViewDisplayMode.Overlay or SplitViewDisplayMode.CompactOverlay;

    /// <summary>
    /// Whether the pane opens over the content in its own mode or in one a container query's setter gives it, written
    /// under that query's <c>@container</c> as the rest of the split view's look (NAVIGATION-154).
    /// </summary>
    public static bool MayOverlay(SplitView split) =>
        Overlays(split) || split.GetVisualAncestors().OfType<Control>().SelectMany(ContainerQueries.All)
            .SelectMany(static query => Setters(query.Style)).Any(static setter => setter.Property == SplitView.DisplayModeProperty && setter.Value is SplitViewDisplayMode.Overlay or SplitViewDisplayMode.CompactOverlay);

    private static IEnumerable<Setter> Setters(StyleBase style) =>
        style.Setters.OfType<Setter>().Concat(style.Children.OfType<StyleBase>().SelectMany(Setters));

    /// <summary>
    /// The pane's state rules as rules nested in the split view's own look (<c>&amp;&gt;.state</c>), so the look a container
    /// query gives the split view, its <c>DisplayMode</c> among it, carries the rules of that mode (NAVIGATION-154).
    /// </summary>
    private static string Nested(string state, string css) =>
        css.Replace($":has(>.{state})", "\u0001", StringComparison.Ordinal).Replace($".{state}", $"&>.{state}", StringComparison.Ordinal).Replace("\u0001", "&", StringComparison.Ordinal);

    /// <summary>Whether a post carries the pane's state: a pane the browser closes over the content in a mode it may take, whose <c>IsPaneOpen</c> is bound to write back.</summary>
    public static bool Posted(SplitView split) =>
        MayOverlay(split) && LocalBindings.Of(split, SplitView.IsPaneOpenProperty) is { } binding && BindingModes.WritesToSource(binding);

    /// <summary>Gives a split view whose pane's state is posted the value a post carries: open while its check box is posted.</summary>
    public static void Bind(SplitView split, string? value)
    {
        if (Posted(split))
        {
            split.SetCurrentValue(SplitView.IsPaneOpenProperty, value is not null);
        }
    }

    private static void WhileOpen(HtmlContext context, SplitView split, string text)
    {
        if (context.Plan.Planning && context.Plan.FlagPath(split, SplitView.IsPaneOpenProperty) is { } path)
        {
            var slot = Flags.Logical(path, fallback: false);
            context.Plan.Add(new ConditionNode(slot.Getter, [new LiteralNode(text)]) { Source = slot.Spec });
        }
        else if (split.IsPaneOpen)
        {
            context.Plan.Literal(text);
        }
    }

    /// <summary>
    /// The pane's looks above the breakpoint, closed (<c>.state:not(:has(&gt;:checked))~.pane</c>) and open (<c>.state:has(&gt;:checked)~.pane</c>),
    /// over the open inline look its pane class gives, along the axis of its placement (a pane on the top or the bottom
    /// takes its length as its height, NAVIGATION-117): an inline pane closes to nothing or, compact, to its compact
    /// length; an overlay pane is placed over the content at its edge, its compact length kept beside the content, the
    /// light-dismiss layer under it while it is open.
    /// </summary>
    private static string StateCss(string state, string pane, SplitView split, double breakpoint, string dismiss)
    {
        var placement = split.PanePlacement;
        var vertical = placement is SplitViewPanePlacement.Top or SplitViewPanePlacement.Bottom;
        var size = vertical ? "height" : "width";
        var compact = CssValues.Px(split.CompactPaneLength);
        var length = Length;
        var (inset, edge) = placement switch
        {
            SplitViewPanePlacement.Right => ("0 0 0 auto", "right"),
            SplitViewPanePlacement.Top => ("0 0 auto 0", "top"),
            SplitViewPanePlacement.Bottom => ("auto 0 0 0", "bottom"),
            _ => ("0 auto 0 0", "left"),
        };
        var placed = $"position:absolute;inset:{inset};{(vertical ? "width" : "height")}:auto;z-index:2;";
        var (closed, open, content) = split.DisplayMode switch
        {
            SplitViewDisplayMode.CompactInline => ($"flex:0 0 {compact};{size}:{compact};overflow:hidden", string.Empty, string.Empty),
            SplitViewDisplayMode.Overlay => ("display:none", placed + $"{size}:{length}", string.Empty),
            SplitViewDisplayMode.CompactOverlay => (placed + $"{size}:{compact};overflow:hidden", placed + $"{size}:{length};overflow:auto", $".{state}~.c{{margin-{edge}:{compact}!important}}"),
            _ => ("display:none", string.Empty, string.Empty),
        };
        var across = vertical ? $".{state}~.{pane}{{position:relative;width:auto;height:{length};flex:0 0 {length}}}" : string.Empty;
        var layer = Overlays(split) ? $".{state}:has(>:checked){{display:block;position:absolute;inset:0;z-index:1;background:{dismiss}}}" : string.Empty;
        return $"@media (min-width:{CssValues.Px(breakpoint)}){{{across}.{state}:not(:has(>:checked))~.{pane}{{{closed}}}"
            + (open.Length > 0 ? $".{state}:has(>:checked)~.{pane}{{{open}}}" : string.Empty)
            + content + layer + "}\n" + (vertical ? string.Empty : Narrow(state, pane, split, breakpoint, edge, dismiss));
    }

    /// <summary>
    /// The pane below the breakpoint, where it is a drawer: open while its state is checked (its bound <c>IsPaneOpen</c>,
    /// or a key binding toggling it), over the split view's own box at the edge of its placement, as Avalonia's template
    /// lays the pane in the split view at any width (Harvest's box overlays the shop under its header, at the right),
    /// its light-dismiss layer as Avalonia's, and, in a compact mode, its compact strip kept in the flow while it is closed,
    /// as Avalonia keeps the compact pane.
    /// A pane opened as a popover by a toggle button stays the window's drawer, slid in from its placement's side.
    /// </summary>
    private static string Narrow(string state, string pane, SplitView split, double breakpoint, string edge, string dismiss)
    {
        var compact = split.DisplayMode is SplitViewDisplayMode.CompactInline or SplitViewDisplayMode.CompactOverlay;
        var length = CssValues.Px(split.CompactPaneLength);
        var right = split.PanePlacement == SplitViewPanePlacement.Right;
        var strip = compact
            ? $".{state}:not(:has(>:checked))~.{pane}{{display:flex;position:sticky;top:0;inset:auto;height:auto;align-self:stretch;max-height:100vh;transform:none;box-shadow:none;transition:none;width:{length};flex:0 0 {length};overflow:hidden}}.{state}:has(>:checked)~.c{{margin-{edge}:{length}}}"
            : string.Empty;
        var side = right ? $".{state}~.{pane}{{inset:0 0 0 auto;transform:translateX(100%)}}.{state}~.{pane}:popover-open{{transform:none}}" : string.Empty;
        var placed = $"position:absolute;inset:{(right ? "0 0 0 auto" : "0 auto 0 0")};height:auto;width:{Length};max-width:100%";
        var layer = Overlays(split) ? $".{state}:has(>:checked){{display:block;position:absolute;inset:0;z-index:2;background:{dismiss}}}" : string.Empty;
        var starting = right ? $"@starting-style{{.{state}~.{pane}:popover-open{{transform:translateX(100%)}}}}\n" : string.Empty;
        return $"@media (max-width:{CssValues.Num(breakpoint - 0.02)}px){{:has(>.{state}){{position:relative}}{side}.{state}:has(>:checked)~.{pane}{{display:flex;transform:none;z-index:3;{placed}}}{strip}{layer}}}\n{starting}";
    }
}

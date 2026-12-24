using System.Globalization;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Markup;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A split view as Avalonia's template lays it out above its breakpoint (<c>a:Web.CollapseBelow</c>), a drawer below it
/// (NAVIGATION-01): its pane open or closed in its display mode, on its side (NAVIGATION-111). The pane's state is a
/// hidden check box before it, checked while open (read from the model by the plan when <c>IsPaneOpen</c> is bound), whose
/// label is the light-dismiss layer of an overlay mode: a click outside the open pane unchecks it, closing the pane as
/// Avalonia's pointer released outside does, and posts it as a change when the state is bound two way (NAVIGATION-112,
/// NAVIGATION-113).
/// </summary>
internal static class SplitViewWriters
{
    public static void Write(HtmlContext context, SplitView split, ParentKind parent)
    {
        var id = Web.GetId(split) ?? "pane";
        var width = split.OpenPaneLength;
        var breakpoint = Web.GetCollapseBelow(split);
        var background = CssValues.Brush(split.PaneBackground) ?? "transparent";
        var pane = "pv" + CssValues.Hash($"{width}|{breakpoint}|{background}");
        context.Sheet.AddRule(pane, CompositeWriters.PaneCss(pane, width, breakpoint, background));
        var right = split.PanePlacement == SplitViewPanePlacement.Right;
        var dismiss = split.UseLightDismissOverlayMode ? ThemeResources.Css(split, "SplitViewLightDismissOverlayBackground", "transparent") : "transparent";
        var key = string.Create(CultureInfo.InvariantCulture, $"{pane}|{split.DisplayMode}|{split.CompactPaneLength}|{right}|{dismiss}");
        var state = "ps" + CssValues.Hash(key);
        context.Sheet.AddRule(state, StateCss(state, pane, split, breakpoint, right, dismiss));
        var style = context.Box(split, parent);
        style.Append(right ? "display:flex;flex-direction:row-reverse;" : "display:flex;flex-direction:row;");
        style.Append(Overlays(split) ? "position:relative;" : string.Empty);
        context.Plan.Literal($"<div class=\"{context.Classes(split, null, style)}\"><label class=\"{state}\"{(Posted(split) ? " data-change" : string.Empty)}><input type=\"checkbox\" hidden");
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

        context.Plan.Literal("</aside><div class=\"c\" style=\"flex:1 1 0;min-width:0\">");
        if (split.Content is Control main)
        {
            context.Write(main, ParentKind.Single);
        }

        context.Plan.Literal("</div></div>");
    }

    /// <summary>Whether the pane opens over the content, closed by a click outside it.</summary>
    public static bool Overlays(SplitView split) => split.DisplayMode is SplitViewDisplayMode.Overlay or SplitViewDisplayMode.CompactOverlay;

    /// <summary>Whether a post carries the pane's state: an overlay pane, which the browser closes, whose <c>IsPaneOpen</c> is bound to write back.</summary>
    public static bool Posted(SplitView split) =>
        Overlays(split) && LocalBindings.Of(split, SplitView.IsPaneOpenProperty) is { } binding && BindingModes.WritesToSource(binding);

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
    /// over the open inline look its pane class gives: an inline pane closes to no width or, compact, to its compact
    /// column; an overlay pane is placed over the content, its compact column kept beside the content, the light-dismiss
    /// layer under it while it is open.
    /// </summary>
    private static string StateCss(string state, string pane, SplitView split, double breakpoint, bool right, string dismiss)
    {
        var compact = CssValues.Px(split.CompactPaneLength);
        var side = right ? "inset:0 0 0 auto" : "inset:0 auto 0 0";
        var placed = $"position:absolute;{side};height:auto;z-index:2;";
        var (closed, open, content) = split.DisplayMode switch
        {
            SplitViewDisplayMode.CompactInline => ($"flex:0 0 {compact};width:{compact};overflow:hidden", string.Empty, string.Empty),
            SplitViewDisplayMode.Overlay => ("display:none", placed + $"width:{CssValues.Px(split.OpenPaneLength)}", string.Empty),
            SplitViewDisplayMode.CompactOverlay => (placed + $"width:{compact};overflow:hidden", placed + $"width:{CssValues.Px(split.OpenPaneLength)};overflow:auto", $".{state}~.c{{margin-{(right ? "right" : "left")}:{compact}!important}}"),
            _ => ("display:none", string.Empty, string.Empty),
        };
        var layer = Overlays(split) ? $".{state}:has(>:checked){{display:block;position:absolute;inset:0;z-index:1;background:{dismiss}}}" : string.Empty;
        return $".{state}{{display:none}}\n@media (min-width:{CssValues.Px(breakpoint)}){{.{state}:not(:has(>:checked))~.{pane}{{{closed}}}"
            + (open.Length > 0 ? $".{state}:has(>:checked)~.{pane}{{{open}}}" : string.Empty)
            + content + layer + "}\n";
    }
}

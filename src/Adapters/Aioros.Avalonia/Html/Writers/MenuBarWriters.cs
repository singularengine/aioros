using System.Text;
using Aioros.Avalonia.Html.Looks;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A menu bar as the APG's menubar pattern: a <c>&lt;menu role="menubar"&gt;</c> of items with their theme's look, each
/// with sub-items opening its menu below it (<see cref="MenuWriters"/>), which a press on the bar reaches as Avalonia's
/// bar item popup lets it (<see cref="OutsidePresses"/>).
/// </summary>
internal static class MenuBarWriters
{
    public static void WriteMenu(HtmlContext context, Menu menu, ParentKind parent)
    {
        context.Sheet.AddRule("mb", ".mb{display:flex;flex-direction:row;align-items:stretch;list-style:none;margin:0;padding:0}.mb>li{display:flex}\n");
        if (menu.Bounds.Width <= 0)
        {
            ThemeLooks.ExpandTemplates(menu);
            menu.Measure(global::Avalonia.Size.Infinity);
            menu.Arrange(new global::Avalonia.Rect(menu.DesiredSize));
        }

        var style = context.Box(menu, parent);
        BoxStyles.Fill(style, menu.Background, menu.BorderBrush, menu.BorderThickness, menu.CornerRadius, menu.Padding);
        style.Append(double.IsNaN(menu.Height) ? string.Empty : $"min-height:{CssValues.Px(Math.Max(Math.Min(menu.Height, menu.MaxHeight), menu.MinHeight))};height:auto;");
        BarLayout(style, menu);
        context.Plan.Literal($"<menu role=\"menubar\" data-aioros-overlay{OutsidePresses.Id(context, menu)} class=\"{context.Classes(menu, "mb", style)}\">");
        foreach (var item in menu.Items)
        {
            context.Plan.Literal("<li role=\"none\">");
            WriteBarItem(context, item, menu);
            context.Plan.Literal("</li>");
        }

        context.Plan.Literal("</menu>");
    }

    /// <summary>
    /// What the bar's template draws around its items: its root border's shadow, the items presenter's vertical alignment
    /// (the items at their own height where it is not stretched) and the items panel's spacing.
    /// </summary>
    private static void BarLayout(StringBuilder style, Menu menu)
    {
        if (menu.GetVisualChildren().FirstOrDefault() is Border { BoxShadow.Count: > 0 } root)
        {
            style.Append("box-shadow:").Append(BoxStyles.Shadow(root.BoxShadow)).Append(';');
        }

        if (menu.Presenter is not { } presenter)
        {
            return;
        }

        style.Append(presenter.VerticalAlignment switch
        {
            global::Avalonia.Layout.VerticalAlignment.Top => "align-items:flex-start;",
            global::Avalonia.Layout.VerticalAlignment.Center => "align-items:center;",
            global::Avalonia.Layout.VerticalAlignment.Bottom => "align-items:flex-end;",
            _ => string.Empty,
        });
        style.Append(presenter.Panel is StackPanel { Spacing: > 0 } panel ? $"gap:{CssValues.Px(panel.Spacing)};" : string.Empty);
    }

    private static void WriteBarItem(HtmlContext context, object? item, Menu menu)
    {
        if (item is not MenuItem menuItem)
        {
            MenuWriters.WriteItem(context, item, menu);
            return;
        }

        if (menuItem.ItemCount == 0)
        {
            MenuWriters.WriteEnabled(context, menuItem, () =>
            {
                var leaf = MenuWriters.Realized(menuItem) ? MenuItemLooks.Of(context, menuItem) : null;
                MenuWriters.WriteLeaf(context, menuItem, leaf, leaf is null ? BarLook(context, menu) : "mbi");
            });
            return;
        }

        var look = MenuWriters.Realized(menuItem) ? MenuItemLooks.Of(context, menuItem) : null;
        var classes = look is null ? BarLook(context, menu) : "mbi " + look.Classes;

        var id = context.NextPopover();
        context.Plan.Literal($"<button type=\"button\" role=\"menuitem\" aria-haspopup=\"menu\" class=\"{classes}\" popovertarget=\"{id}\" style=\"anchor-name:--{id}\"{MenuWriters.Disabled(menuItem)}>");
        OneLineTexts.Write(context, ItemLooks.Part<ContentPresenter>(menuItem, "PART_HeaderPresenter"), menuItem.Header, () => MenuWriters.WriteHeader(context, menuItem));
        context.Plan.Literal("</button>");
        MenuWriters.WriteSubMenu(context, id, menuItem, menu, Placements.Of(PlacementMode.BottomEdgeAlignedLeft, 0, 0, mirrored: Placements.RightToLeft(menuItem)));
    }

    /// <summary>A menu bar item's look from Fluent's resources, for a bar Avalonia did not lay out.</summary>
    private static string BarLook(HtmlContext context, Menu menu)
    {
        var padding = ThemeResources.Css(menu, "MenuBarItemPadding", "6px 10px");
        var foreground = ThemeResources.Css(menu, "MenuFlyoutItemForeground", "inherit");
        var hover = ThemeResources.Css(menu, "MenuFlyoutItemBackgroundPointerOver", "rgba(0,0,0,.05)");
        var classes = "mbi mb" + CssValues.Hash(padding + foreground + hover);
        context.Sheet.AddRule("mbi", ".mbi{display:flex;align-items:center;gap:8px;border:0;background:none;font-size:14px}.mbi:disabled{opacity:.45;cursor:default}\n");
        context.Sheet.AddRule(classes[4..], $".{classes[4..]}{{padding:{padding};color:{foreground}}}.{classes[4..]}:hover:not(:disabled),.{classes[4..]}:focus-visible,.{classes[4..]}:has(+:popover-open){{background:{hover}}}\n");
        return classes;
    }
}

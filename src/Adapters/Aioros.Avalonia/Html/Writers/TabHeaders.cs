using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>The headers of a tab strip's and a tab control's tabs: their class and their content.</summary>
internal static class TabHeaders
{
    /// <summary>A tab's own size and minimum height, and the line height its header presenter sets.</summary>
    private static void Sizing(StringBuilder style, TemplatedControl item)
    {
        style.Append(item.MinHeight > 0 ? $"min-height:{CssValues.Px(item.MinHeight)};" : string.Empty);
        BoxStyles.Size(style, item);
        var line = ItemLooks.Part<ContentPresenter>(item, "PART_ContentPresenter")?.GetValue(TextBlock.LineHeightProperty) ?? double.NaN;
        style.Append(double.IsFinite(line) && line > 0 ? $"line-height:{CssValues.Px(line)};" : string.Empty);
    }

    /// <summary>The class that stretches a tab's header control when the tab and the header both stretch it, or null.</summary>
    private static string? Stretched(HtmlContext context, TemplatedControl item)
    {
        if (item is not HeaderedContentControl { HorizontalContentAlignment: HorizontalAlignment.Stretch, Header: Control { HorizontalAlignment: HorizontalAlignment.Stretch } header } || !double.IsNaN(header.Width))
        {
            return null;
        }

        context.Sheet.AddRule("tbs", $"{ItemLooks.Through(".tbs>:last-child")}{{flex:1 1 auto;min-width:0}}\n");
        return "tbs";
    }

    /// <summary>
    /// A tab's header: its presenter's content, in Fluent's tab templates a text kept on one line and clipped at the tab's
    /// content box as the text block Avalonia's presenter builds for it is (<see cref="OneLineTexts.Write"/>); another
    /// theme's template places its presenter's text itself.
    /// </summary>
    public static void Write(HtmlContext context, Control container)
    {
        var presenter = ItemParts.Presenter(container, "PART_ContentPresenter");
        void Content() => ItemParts.Content(context, presenter, ParentKind.Row, ListWriters.Looked(container));
        if (container is TemplatedControl item && ThemeLooks.FromFluent(item, item.GetType()))
        {
            OneLineTexts.Write(context, presenter, presenter?.Content, Content);
            return;
        }

        Content();
    }

    /// <summary>
    /// The class of a tab, no wider than its strip when the strip's items panel is a horizontal wrap panel, which measures
    /// each item at its own width so that Avalonia gives an item no more than that width (<c>WrapPanel.MeasureOverride</c>,
    /// <c>Layoutable.MeasureCore</c> clamping a desired size to the available one).
    /// </summary>
    public static string Class(HtmlContext context, Control container, string selected = ItemLooks.Checked, bool bounded = false)
    {
        var button = selected != ItemLooks.Checked;
        var style = new StringBuilder("position:relative;display:flex;flex-direction:row;align-items:center;cursor:pointer;white-space:nowrap;");
        style.Append(bounded ? "min-width:0;max-width:100%;" : string.Empty);
        if (container is not TemplatedControl item || ItemLooks.Part<Border>(container, "PART_LayoutRoot") is not { } root)
        {
            return context.Classes(container, null, style);
        }

        BoxStyles.Font(style, item.FontSize, item.FontWeight, null);
        var padding = item.Padding + (ItemLooks.Part<ContentPresenter>(item, "PART_ContentPresenter")?.Margin ?? default);
        style.Append(padding != default ? CssValues.Padding(padding) : button ? "padding:0;" : string.Empty);
        Sizing(style, item);
        style.Append(item.Margin != default ? CssValues.Margin(item.Margin) : string.Empty);
        style.Append(root.CornerRadius != default ? $"border-radius:{CssValues.Px(root.CornerRadius.TopLeft)};" : string.Empty);
        style.Append(root.BorderThickness != default ? $"border-width:{BoxStyles.Edges(root.BorderThickness)};border-style:solid;" : button ? "border-width:0;" : string.Empty);
        style.Append(!item.IsEffectivelyEnabled && item.Opacity < 1 ? $"opacity:{CssValues.Num(item.Opacity)};" : string.Empty);
        var look = CssValues.Join(ItemLooks.Class(context, item, root, root, selected), Stretched(context, item));
        var pipe = ItemLooks.Pipe(container);
        if (pipe.Length > 0)
        {
            var name = "tb" + CssValues.Hash(pipe);
            context.Sheet.AddRule(name, string.Create(CultureInfo.InvariantCulture, $".{name}::after{{content:\"\";position:absolute;display:none;{pipe}}}.{name}{selected}::after{{display:block}}\n"));
            look = CssValues.Join(look, name);
        }

        return context.Classes(container, look, style);
    }
}

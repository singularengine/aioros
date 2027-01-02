using Aioros.Markup;
using System.Globalization;
using System.Text;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Templating;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

internal static class TextWriters
{
    private static readonly AvaloniaProperty[] InlineStyles =
    [
        TextElement.FontSizeProperty, TextElement.FontWeightProperty, TextElement.FontStyleProperty, TextElement.ForegroundProperty,
        TextElement.BackgroundProperty, Inline.TextDecorationsProperty,
    ];


    public static void WriteTextBlock(HtmlContext context, TextBlock text, ParentKind parent) =>
        WriteText(context, text, parent, null, null, null);

    public static void WriteSelectable(HtmlContext context, SelectableTextBlock text, ParentKind parent)
    {
        string? selection = null;
        if (CssValues.Brush(text.SelectionBrush) is { } background)
        {
            var foreground = CssValues.Brush(text.SelectionForegroundBrush) is { } color ? $";color:{color}" : string.Empty;
            selection = "sl" + CssValues.Hash(background + foreground);
            context.Sheet.AddRule(selection, $".{selection}::selection{{background:{background}{foreground}}}\n");
        }

        WriteText(context, text, parent, selection, "-webkit-user-select:text;user-select:text;cursor:text;", null);
    }

    public static void WriteAccessText(HtmlContext context, AccessText text, ParentKind parent) =>
        WriteText(context, text, parent, null, null, Slots.FormatOf("access"));

    /// <summary>
    /// A label as Avalonia's: a press or its access key focuses its target and does nothing else (<c>Label.LabelActivated</c>),
    /// so it names its target with <c>data-aioros-for</c>, which the page's script focuses, rather than HTML's <c>for</c>,
    /// which would also press a check box and give the target the label's hover and press (TEXT-231); the target is named by
    /// it through <c>aria-labelledby</c>.
    /// </summary>
    public static void WriteLabel(HtmlContext context, Label label, ParentKind parent)
    {
        var style = context.Box(label, parent);
        BoxStyles.Font(style, label.FontSize, label.FontWeight, label.Foreground);
        BoxStyles.Fill(style, label.Background, label.BorderBrush, label.BorderThickness, label.CornerRadius, label.Padding);
        ThemeLooks.ExpandTemplates(label);
        style.Append(ItemParts.Presenter(label, "PART_ContentPresenter")?.GetValue(TextBlock.LineHeightProperty) is { } line and > 0 ? $"line-height:{CssValues.Px(line)};" : string.Empty);
        style.Append(OneLineTexts.Of(label));
        style.Append(OneLineTexts.Writes(label) ? ButtonWriters.ContentAlignment(context, label, null) : string.Empty);
        context.Plan.Literal("<label");
        context.Attributes(label);
        var bound = context.Plan.Planning && label.Content is not Control && context.Plan.ReadsModel(label, ContentControl.ContentProperty);
        var (text, key) = label.Content is string content ? StripAccessKey(content) : (null, null);
        context.Plan.Literal(Targeting(context, label, key));

        context.Root(label, null, style, attributes: false);
        context.Plan.Literal(">");
        if (bound)
        {
            if (!ContentTexts.Write(context.Plan, label, access: true))
            {
                context.Plan.Fail("Label.Content is bound to a path the plan cannot follow");
            }
        }
        else if (text is not null)
        {
            context.Plan.Text(text);
        }
        else
        {
            context.Content(label.Content);
        }

        context.Plan.Literal("</label>");
    }

    private static string Targeting(HtmlContext context, Label label, char? key)
    {
        if (label.Target is not Control target || (Web.GetId(target) ?? context.Ids.Of(target)) is not { } id)
        {
            return string.Empty;
        }

        var own = Web.GetId(label) is null && context.Ids.LabelId(label) is { } named ? $" id=\"{named}\"" : string.Empty;
        var access = key is { } letter && !LocalBindings.IsBound(label, ContentControl.ContentProperty) ? $" accesskey=\"{CssValues.Encode(char.ToLowerInvariant(letter).ToString())}\"" : string.Empty;
        return $"{own} data-aioros-for=\"{CssValues.Encode(id)}\"{access}";
    }

    public static (string Text, char? Key) StripAccessKey(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return (string.Empty, null);
        }

        var marker = AccessKeyMarker(text);
        char? key = null;
        if (marker >= 0 && marker < text.Length - 1)
        {
            key = text[marker + 1];
            text = text.Remove(marker, 1);
        }

        return (text.Replace("__", "_", StringComparison.Ordinal), key);
    }

    public static void WriteValue(HtmlContext context, AvaloniaObject target, AvaloniaProperty property, Format format)
    {
        if (context.Plan.Planning && target is AccessText && ContentTexts.Owner(context.Plan, target, property) is { } owner && ContentTexts.Write(context.Plan, owner.Owner, owner.Property, access: true))
        {
            return;
        }

        if (context.Plan.Planning && context.Plan.BoundPath(target, property) is { } path)
        {
            var slot = Slots.Path(path);
            context.Plan.Add(new ValueNode(slot.Getter, format.Formatter) { Source = slot.Spec, FormatSpec = format.Spec });
            return;
        }

        context.Plan.Text(format.Apply(target.GetValue(property)));
    }

    /// <summary>Whether the control is a text that wraps its lines, whose bound <c>MaxHeight</c> its class holds to whole lines (<see cref="WholeLines"/>).</summary>
    internal static bool Wraps(Control control) => control is TextBlock { TextWrapping: not TextWrapping.NoWrap };

    /// <summary>The text's <see cref="Web.TextWrapProperty"/> as CSS's <c>text-wrap</c>, when it is a value CSS knows.</summary>
    internal static string TextWrap(Control control) => Web.GetTextWrap(control) is "balance" or "pretty" ? $"text-wrap:{Web.GetTextWrap(control)};" : string.Empty;

    private static int AccessKeyMarker(string text)
    {
        var index = text.IndexOf('_', StringComparison.Ordinal);
        while (index >= 0 && index + 1 < text.Length && text[index + 1] == '_')
        {
            index = text.IndexOf('_', index + 2);
        }

        return index;
    }

    /// <summary>
    /// The least height of a text, which Avalonia lays out one line tall even with nothing to show
    /// (<c>TextBlock.MeasureOverride</c> measures its text layout, whose empty line keeps the font's line height; Shelf's
    /// empty notice), where an empty element has none: one line of its own line height (<c>1lh</c>) with its padding, for
    /// every text whose height is not set or capped, so its look is the same whatever text the model gives it. Inside an
    /// ancestor that holds its height it is the empty text's alone (<c>:empty</c>, a class of its own): a text with
    /// something to show is arranged there in a smaller slot and clipped at its bounds as Avalonia clips it
    /// (<c>TextBlock.ArrangeOverride</c>), which a least height would push past the slot.
    /// </summary>
    private static (string? Class, string Style) Unwritten(StyleSheet sheet, TextBlock text)
    {
        if (!double.IsNaN(text.Height) || !double.IsPositiveInfinity(text.MaxHeight) || text.MinHeight != 0)
        {
            return (null, string.Empty);
        }

        var padding = text.Padding.Top + text.Padding.Bottom;
        var least = padding > 0 ? $"min-height:calc(1lh + {CssValues.Px(padding)});" : "min-height:1lh;";
        if (!HeldHigh(text))
        {
            return (null, least);
        }

        var name = padding > 0 ? "tu" + CssValues.Hash(CssValues.Px(padding)) : "tu";
        sheet.AddRule(name, $".{name}:empty{{{least}}}\n");
        return (name, string.Empty);
    }

    private static bool HeldHigh(Control text) =>
        text.GetVisualAncestors().OfType<Layoutable>().TakeWhile(static ancestor => ancestor is not TopLevel).Any(static ancestor =>
            !double.IsNaN(ancestor.Height) || double.IsFinite(ancestor.MaxHeight)
            || LocalBindings.IsBound(ancestor, Layoutable.HeightProperty) || LocalBindings.IsBound(ancestor, Layoutable.MaxHeightProperty));

    private static void WriteText(HtmlContext context, TextBlock text, ParentKind parent, string? baseClass, string? extra, Format? format)
    {
        var tag = AutomationSemantics.Heading(text, context.Sheet) ?? WebTags.Text(text, context.Sheet) ?? (text.Classes.Contains("h1") ? "h1" : text.Classes.Contains("h2") ? "h2" : "div");
        var style = context.Box(text, parent);
        var inheritedSize = InheritedText.Read(text, TextElement.FontSizeProperty, "font-size");
        BoxStyles.Font(style, LocalBindings.IsBound(text, TextElement.FontSizeProperty) || inheritedSize is not null ? double.NaN : text.FontSize, text.FontWeight, LocalBindings.IsBound(text, TextElement.ForegroundProperty) || context.ColorFromItem(text) ? null : text.Foreground, text.Bounds.Size);
        style.Append(inheritedSize);
        style.Append(Typeface(text, context.Sheet));
        style.Append(text.TextWrapping == TextWrapping.NoWrap ? "white-space:pre;" : "white-space:pre-wrap;overflow-wrap:anywhere;");
        style.Append(TextWrap(text));
        style.Append(text.Padding == default || LocalBindings.IsBound(text, TextBlock.PaddingProperty) ? string.Empty : $"padding:{BoxStyles.Edges(text.Padding)};");
        style.Append(CssValues.Paint(text.Background, text.Bounds.Size) is { } background ? $"background:{background};" : string.Empty);
        style.Append(Clamp(text));
        style.Append(WholeLines(text));
        style.Append(Aligned(text.TextAlignment));
        style.Append(LineHeight(text));
        var least = Unwritten(context.Sheet, text);
        style.Append(least.Style);
        style.Append(TextDecoration(text));
        style.Append(Features(text));
        style.Append(extra);
        context.Plan.Literal($"<{tag}{AutomationSemantics.Attributes(context, text, tag)}");
        context.Root(text, CssValues.Join(Shimmers.Mark(text, context.Sheet, baseClass), least.Class), style);
        context.Plan.Literal(Panels.WrappedTexts.Mark(context, text) + ">");
        WriteContent(context, text, format);
        context.Plan.Literal($"</{tag}>");
    }

    /// <summary>The text's inlines, bound ones as the slot of their converter (<see cref="BoundInlines"/>), or its text.</summary>
    private static void WriteContent(HtmlContext context, TextBlock text, Format? format)
    {
        if (context.Plan.Planning && BoundInlines.Bound(text))
        {
            BoundInlines.Write(context, text, inline => Look(context, inline));
        }
        else if (text.Inlines is { Count: > 0 } inlines)
        {
            WriteInlines(context, inlines);
        }
        else if (format is null)
        {
            context.Plan.Value(text, TextBlock.TextProperty);
        }
        else
        {
            WriteValue(context, text, TextBlock.TextProperty, format.Value);
        }
    }

    /// <summary>
    /// The text's alignment, Avalonia's <c>Justify</c> as CSS's, whose last line is aligned to the start as Avalonia aligns it.
    /// <c>Left</c> and <c>Right</c> are physical and <c>Start</c> and <c>End</c> follow the flow (Avalonia 12.2.1
    /// <c>src/Avalonia.Base/Media/TextFormatting/TextLineImpl.cs:1583-1611</c>), so a left-aligned text stays at its left in a
    /// right-to-left page, where the inherited <c>start</c> would put it at its right (TEXT-248).
    /// </summary>
    private static string Aligned(TextAlignment alignment) => alignment switch
    {
        TextAlignment.Center => "text-align:center;",
        TextAlignment.Left => "text-align:left;",
        TextAlignment.Right => "text-align:right;",
        TextAlignment.End => "text-align:end;",
        TextAlignment.Justify => "text-align:justify;",
        _ => string.Empty,
    };

    /// <summary>The text's line height: its own, none when it is bound (its slot writes it), or the one a panel's binding gives it.</summary>
    private static string LineHeight(TextBlock text) =>
        InheritedText.Read(text, TextBlock.LineHeightProperty, "line-height")
        ?? (double.IsNaN(text.LineHeight) || LocalBindings.IsBound(text, TextBlock.LineHeightProperty) ? string.Empty : $"line-height:{CssValues.Px(text.LineHeight)};");

    /// <summary>The OpenType features the text turns on or off (tabular digits for a progress, shadcn/ui's <c>tabular-nums</c>), as CSS's <c>font-feature-settings</c>.</summary>
    private static string Features(TextBlock text) =>
        text.FontFeatures is { Count: > 0 } features
            ? "font-feature-settings:" + string.Join(',', features.Select(static feature => string.Create(CultureInfo.InvariantCulture, $"\"{feature.Tag}\" {feature.Value}"))) + ";"
            : string.Empty;

    /// <summary>The text's own decorations or those its template's presenter gives it, with the underline's offset.</summary>
    private static string TextDecoration(TextBlock text) =>
        text.TextDecorations is { Count: > 0 } decorations
            ? $"text-decoration:{Decorations(decorations)};" + (Underlines.Offset(text, decorations) is not "auto" and var offset ? $"text-underline-offset:{offset};" : string.Empty)
            : string.Empty;

    /// <summary>
    /// How a text is cut: a wrapping text with <c>MaxLines</c> after that many lines, with an ellipsis where it trims
    /// (Tailwind's <c>line-clamp</c>), else its trimming on its one line; a text is clipped to its box as every control
    /// whose <c>ClipToBounds</c> is true (<see cref="Clipping"/>), a text block's by default, so a line that does not wrap
    /// does not run on over its neighbours (a star column's title under its Auto column's badge).
    /// </summary>
    private static string Clamp(TextBlock text)
    {
        var trims = text.TextTrimming != TextTrimming.None;
        if (text.MaxLines <= 0 || text.TextWrapping == TextWrapping.NoWrap)
        {
            return trims ? "overflow:hidden;text-overflow:ellipsis;" : string.Empty;
        }

        return trims
            ? string.Create(CultureInfo.InvariantCulture, $"display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:{text.MaxLines};overflow:hidden;")
            : string.Create(CultureInfo.InvariantCulture, $"max-height:{text.MaxLines}lh;overflow:hidden;");
    }

    /// <summary>
    /// A wrapping text's <c>MaxHeight</c> as the whole lines that fit in it: Avalonia measures a control in its size limits
    /// (<c>Layoutable.MeasureCore</c> constrains the available size by <c>MaxHeight</c>), the text block lays its text out
    /// in that height (<c>TextBlock.CreateTextLayout</c>) and the layout stops before the first line that would pass it,
    /// keeping one at least (<c>TextLayout</c>'s height limit), so the box is as tall as those lines and the next line is
    /// not drawn; with trimming, the last line kept ends in an ellipsis. CSS rounds the room down to whole line heights
    /// and clips the rest (TEXT-234). A bound limit is its slot's custom property, rounded down the same way. The room is
    /// the height Avalonia measures the text in, its <c>Height</c> or <c>MaxHeight</c> held to its <c>MinHeight</c>
    /// (<c>Layoutable.MeasureCore</c>'s <c>MinMax</c>); a box its height or its minimum keeps taller than those lines draws
    /// no more of them: its bottom padding becomes a transparent border reaching down to its height, which the clip leaves
    /// out where it would show the next line's top.
    /// </summary>
    private static bool SizeBound(TextBlock text) =>
        LocalBindings.IsBound(text, Layoutable.HeightProperty) || LocalBindings.IsBound(text, Layoutable.MinHeightProperty) || LocalBindings.IsBound(text, Layoutable.MaxHeightProperty);

    private static string WholeLines(TextBlock text)
    {
        var padding = text.Padding.Top + text.Padding.Bottom;
        if (text.TextWrapping != TextWrapping.NoWrap && LocalBindings.IsBound(text, Layoutable.MaxHeightProperty))
        {
            return $"max-height:calc(max(1lh,round(down,calc(var({BoundStyles.WholeLines}) - {CssValues.Px(padding)}),1lh)) + {CssValues.Px(padding)});overflow:hidden;";
        }

        var most = Math.Max(Math.Min(double.IsNaN(text.Height) ? double.PositiveInfinity : text.Height, text.MaxHeight), text.MinHeight);
        if (text.TextWrapping == TextWrapping.NoWrap || !double.IsFinite(most) || SizeBound(text))
        {
            return string.Empty;
        }

        var room = Math.Max(0, most - padding);
        var lines = $"max(1lh,round(down,{CssValues.Px(room)},1lh))";
        var kept = text.MaxLines > 0 ? $"min({text.MaxLines}lh,{lines})" : lines;
        var floor = double.IsNaN(text.Height) ? text.MinHeight : most;
        var height = floor > 0 && !LocalBindings.IsBound(text, TextBlock.PaddingProperty)
            ? $"max-height:max(calc({kept} + {CssValues.Px(padding)}),{CssValues.Px(floor)});overflow:hidden;padding-bottom:0;border-bottom:max({CssValues.Px(text.Padding.Bottom)},calc({CssValues.Px(floor - text.Padding.Top)} - {kept})) solid transparent;"
            : $"max-height:calc({kept} + {CssValues.Px(padding)});overflow:hidden;";
        if (text.TextTrimming == TextTrimming.None || (double.IsNaN(text.LineHeight) ? LineSpacing.Line(text, text.FontSize) : text.LineHeight) is not { } line || line <= 0)
        {
            return height;
        }

        var count = Math.Max(1, (int)Math.Floor(room / line));
        return height + string.Create(CultureInfo.InvariantCulture, $"display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:{(text.MaxLines > 0 ? Math.Min(count, text.MaxLines) : count)};");
    }

    /// <summary>The text's letter spacing, added after each character as Avalonia adds it, and its italic or oblique face, an upright one Avalonia slants where the font has none.</summary>
    private static string Typeface(TextBlock text, StyleSheet sheet) =>
        (text.LetterSpacing != 0 ? $"letter-spacing:{CssValues.Px(text.LetterSpacing)};" : string.Empty) + text.FontStyle switch
        {
            FontStyle.Italic => "font-style:italic;",
            FontStyle.Oblique => "font-style:oblique;",
            _ => string.Empty,
        } + FontFaces.Upright(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch, sheet);

    private static void WriteInlines(HtmlContext context, InlineCollection inlines)
    {
        foreach (var inline in inlines)
        {
            WriteInline(context, inline);
        }
    }

    private static void WriteInline(HtmlContext context, Inline inline)
    {
        if (context.Plan.Planning && InlineStyles.FirstOrDefault(property => context.Plan.ReadsModel(inline, property)) is { } bound)
        {
            context.Plan.Fail($"{inline.GetType().Name}.{bound.Name} is bound");
        }

        if (inline is Run or Span && LinkAddresses.Links(inline))
        {
            WriteLinked(context, inline);
            return;
        }

        switch (inline)
        {
            case Run run:
                WriteRun(context, run);
                break;
            case LineBreak:
                context.Plan.Literal("<br>");
                break;
            case InlineUIContainer { Child: { } child } container:
                context.Plan.Literal($"<span class=\"{context.Sheet.Class(null, new StringBuilder(Embedded(container.BaselineAlignment)))}\">");
                context.Write(child, ParentKind.Row);
                context.Plan.Literal("</span>");
                break;
            case Span span:
                WriteSpan(context, span);
                break;
        }
    }

    /// <summary>
    /// A run or a span with <c>a:Web.Href</c>: an <c>&lt;a href&gt;</c> inside the text holding the inline as it is
    /// written without one, its color and its underline taken from the text unless the inline sets its own, as WinUI's
    /// <c>Hyperlink</c> inline sits in its paragraph.
    /// </summary>
    private static void WriteLinked(HtmlContext context, Inline inline)
    {
        context.Sheet.AddRule("il", ":where(a.il){color:inherit;text-decoration:inherit}\n");
        context.Plan.Literal("<a");
        LinkAddresses.Write(context.Plan, inline);
        context.Plan.Literal(" class=\"il\">");
        if (inline is Run run)
        {
            WriteRun(context, run);
        }
        else
        {
            WriteSpan(context, (Span)inline);
        }

        context.Plan.Literal("</a>");
    }

    private static void WriteRun(HtmlContext context, Run run)
    {
        var classes = context.Sheet.Class(null, InlineStyle(run, null, context.Sheet));
        context.Plan.Literal(classes.Length == 0 ? string.Empty : $"<span class=\"{classes}\">");
        context.Plan.Value(run, Run.TextProperty);
        context.Plan.Literal(classes.Length == 0 ? string.Empty : "</span>");
    }

    /// <summary>The element and the class a run or a span is written with: none for a run without a style of its own.</summary>
    private static (string Tag, string Class) Look(HtmlContext context, Inline inline)
    {
        if (inline is not Span span)
        {
            return (string.Empty, context.Sheet.Class(null, InlineStyle(inline, null, context.Sheet)));
        }

        var (tag, implied) = Element(span);
        return (tag, context.Sheet.Class(null, InlineStyle(span, implied, context.Sheet)));
    }

    private static (string Tag, AvaloniaProperty? Implied) Element(Span span) => span switch
    {
        Bold => ("b", TextElement.FontWeightProperty),
        Italic => ("i", TextElement.FontStyleProperty),
        Underline => ("u", Inline.TextDecorationsProperty),
        _ => ("span", null),
    };

    private static void WriteSpan(HtmlContext context, Span span)
    {
        var (tag, implied) = Element(span);
        var classes = context.Sheet.Class(null, InlineStyle(span, implied, context.Sheet));
        context.Plan.Literal(classes.Length == 0 ? $"<{tag}>" : $"<{tag} class=\"{classes}\">");
        WriteInlines(context, span.Inlines);
        context.Plan.Literal($"</{tag}>");
    }

    /// <summary>
    /// How an embedded control stands on its line, by its <c>BaselineAlignment</c>: on the line's baseline by default, as
    /// Avalonia's <c>EmbeddedControlRun</c> sets a control's bottom there (CSS sets an inline flex box without text by its
    /// bottom too, and one holding text by that text's baseline), or aligned as CSS's <c>vertical-align</c> names the same place.
    /// </summary>
    private static string Embedded(BaselineAlignment alignment) => alignment switch
    {
        BaselineAlignment.Top => "display:inline-flex;vertical-align:top;",
        BaselineAlignment.Center => "display:inline-flex;vertical-align:middle;",
        BaselineAlignment.Bottom => "display:inline-flex;vertical-align:bottom;",
        BaselineAlignment.TextTop => "display:inline-flex;vertical-align:text-top;",
        BaselineAlignment.TextBottom => "display:inline-flex;vertical-align:text-bottom;",
        BaselineAlignment.Subscript => "display:inline-flex;vertical-align:sub;",
        BaselineAlignment.Superscript => "display:inline-flex;vertical-align:super;",
        _ => "display:inline-flex;vertical-align:baseline;",
    };

    private static StringBuilder InlineStyle(Inline inline, AvaloniaProperty? implied, StyleSheet sheet)
    {
        bool Set(AvaloniaProperty property) => property != implied && InheritedValues.Own(inline, property);
        var style = new StringBuilder();
        style.Append(Set(TextElement.FontSizeProperty) ? $"font-size:{CssValues.Px(inline.FontSize)};" : string.Empty);
        style.Append(Set(TextElement.FontWeightProperty) ? string.Create(CultureInfo.InvariantCulture, $"font-weight:{(int)inline.FontWeight};") : string.Empty);
        style.Append(Set(TextElement.FontStyleProperty) ? $"font-style:{(inline.FontStyle == FontStyle.Normal ? "normal" : "italic")};" : string.Empty);
        style.Append(Slanted(inline, implied, sheet));
        style.Append(Set(TextElement.ForegroundProperty) && CssValues.Brush(inline.Foreground) is { } color ? $"color:{color};" : string.Empty);
        style.Append(Set(TextElement.BackgroundProperty) && CssValues.Brush(inline.Background) is { } background ? $"background:{background};" : string.Empty);
        style.Append(Set(Inline.TextDecorationsProperty) ? $"text-decoration:{Decorations(inline.TextDecorations)};" : string.Empty);
        style.Append(Set(Inline.TextDecorationsProperty) && Underlines.Offset(inline, inline.TextDecorations) is not "auto" and var offset ? $"text-underline-offset:{offset};" : string.Empty);
        style.Append(inline.BaselineAlignment == BaselineAlignment.Baseline ? string.Empty : Standing(inline.BaselineAlignment));
        style.Append(Lined(inline, style.Length > 0));
        return style;
    }

    /// <summary>The line height of a run written as an element of a text with a line height: the text's, as Avalonia lays each of its lines at that height.</summary>
    private static string Lined(Inline inline, bool styled) =>
        (inline is Span || styled) && inline.FindLogicalAncestorOfType<TextBlock>() is { LineHeight: not double.NaN } ? "line-height:inherit;" : string.Empty;

    /// <summary>The family of a run whose own style or weight Avalonia draws by slanting an upright face (<see cref="FontFaces.Upright"/>).</summary>
    private static string? Slanted(Inline inline, AvaloniaProperty? implied, StyleSheet sheet) =>
        (implied != TextElement.FontStyleProperty && InheritedValues.Own(inline, TextElement.FontStyleProperty)) || (implied != TextElement.FontWeightProperty && InheritedValues.Own(inline, TextElement.FontWeightProperty))
            ? FontFaces.Upright(inline.FontFamily, inline.FontStyle, inline.FontWeight, inline.FontStretch, sheet)
            : null;

    /// <summary>
    /// Where a run stands on its line, as Avalonia's text line offsets it (<c>TextLineImpl.GetBaselineOffset</c>, read in
    /// Avalonia 12.2.1): a superscript's box at the top of the line, which raises a smaller run (a footnote mark), a
    /// subscript's and a bottom's at its bottom, a centered one in its middle.
    /// </summary>
    private static string Standing(BaselineAlignment alignment) => alignment switch
    {
        BaselineAlignment.Superscript => "vertical-align:top;",
        BaselineAlignment.Subscript or BaselineAlignment.Bottom or BaselineAlignment.TextBottom => "vertical-align:bottom;",
        BaselineAlignment.Center => "vertical-align:middle;",
        _ => string.Empty,
    };

    private static string Decorations(TextDecorationCollection? decorations)
    {
        var lines = (decorations ?? []).Select(decoration => decoration.Location switch
        {
            TextDecorationLocation.Underline => "underline",
            TextDecorationLocation.Strikethrough => "line-through",
            TextDecorationLocation.Overline => "overline",
            _ => null,
        }).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        return lines.Count == 0 ? "none" : string.Join(' ', lines);
    }
}

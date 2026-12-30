using Aioros.Markup;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

internal static class TextInputWriters
{
    private static readonly ValueFormatter Invariant = value => value switch
    {
        decimal number => number.ToString("0.############################", CultureInfo.InvariantCulture),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => string.Empty,
    };

    private const string NoSpin = "nsp";

    /// <summary>The input types of the HTML specification a text box may take (<c>a:Web.InputType</c>); any other is written <c>text</c>, as the browser reads an unknown type (TEXT-61).</summary>
    private static readonly System.Collections.Frozen.FrozenSet<string> TextTypes =
        System.Collections.Frozen.FrozenSet.Create(StringComparer.Ordinal, "text", "search", "email", "tel", "url", "password", "number", "date", "time", "datetime-local", "month", "week");

    public static void WriteTextBox(HtmlContext context, TextBox box, ParentKind parent)
    {
        var area = box.AcceptsReturn ? Rule(context, "ta", ".ta{field-sizing:content;resize:none}textarea:where(.ta){width:auto}\n")
            : Sized(context, box);
        var type = box.PasswordChar != '\0' ? "password" : Web.GetInputType(box) is { } typed && TextTypes.Contains(typed) ? typed : "text";
        if (!box.AcceptsReturn && Placed(box) is { } placed)
        {
            WriteFramed(context, box, parent, type, placed);
            return;
        }

        var classes = FieldLooks.Classes(context, box, parent, box, null, area);
        Open(context, box, box.AcceptsReturn ? "<textarea" : $"<input type=\"{type}\"", classes);
        Flags(context, box, box.PlaceholderText, box.MaxLength, TextBox.IsReadOnlyProperty);
        context.Plan.Literal(Forms.TextSelections.Mark(context.Plan, box));
        if (!box.AcceptsReturn)
        {
            context.Plan.Literal(" value=\"");
            context.Plan.Value(box, TextBox.TextProperty);
            context.Plan.Literal("\">");
            return;
        }

        context.Plan.Literal(box.TextWrapping == TextWrapping.NoWrap ? " wrap=\"off\">" : ">");
        context.Plan.Value(box, TextBox.TextProperty);
        context.Plan.Literal("</textarea>");
    }

    /// <summary>
    /// Where a single-line box taller than its line places it, as Fluent's template places its <c>TextPresenter</c> by the
    /// box's <c>VerticalContentAlignment</c> (<c>Stretch</c> and <c>Top</c> at the top, <c>Bottom</c> at the bottom), or
    /// nothing for a centred box or one whose line, centred as Chromium centres an <c>&lt;input&gt;</c>'s, is at most
    /// <see cref="MostOff"/> pixel from where Avalonia draws it (Fluent's own 32 px box, 2 px taller than its line).
    /// </summary>
    private const double MostOff = 1;

    /// <summary>What decides whether a box is taller than its line: bound to the model, it could decide differently for another value than the compiled page's, so the box stays a plain <c>&lt;input&gt;</c>.</summary>
    private static readonly AvaloniaProperty[] Sizing =
        [Layoutable.HeightProperty, Layoutable.MinHeightProperty, TemplatedControl.PaddingProperty, TemplatedControl.BorderThicknessProperty, TextBox.LineHeightProperty, TemplatedControl.FontSizeProperty, TextBox.VerticalContentAlignmentProperty];

    private static string? Placed(TextBox box)
    {
        if (box.VerticalContentAlignment == VerticalAlignment.Center || Sizing.Any(property => LocalBindings.IsBound(box, property))
            || (!double.IsNaN(box.LineHeight) && box.LineHeight > 0 ? box.LineHeight : LineSpacing.Line(box, box.FontSize)) is not { } text)
        {
            return null;
        }

        var line = text + box.Padding.Top + box.Padding.Bottom + box.BorderThickness.Top + box.BorderThickness.Bottom;
        var height = Math.Max(box.MinHeight, double.IsNaN(box.Height) ? 0 : box.Height);
        return height <= line + MostOff * 2 ? null : box.VerticalContentAlignment == VerticalAlignment.Bottom ? "tbe" : "tbw";
    }

    /// <summary>
    /// A text box taller than its line written as Fluent's template draws it (TEXT-205): a <c>&lt;label&gt;</c> with its
    /// border, padding, height and states, holding the <c>&lt;input&gt;</c> at the top or the bottom, as its
    /// <c>TextPresenter</c> sits in the border by the box's <c>VerticalContentAlignment</c>.
    /// </summary>
    private static void WriteFramed(HtmlContext context, TextBox box, ParentKind parent, string type, string placed)
    {
        var look = FieldLooks.Classes(context, box, parent, box, null, null, framed: true);
        context.Sheet.AddRule("tbw", ":where(.tbw){display:flex;flex-direction:column;justify-content:flex-start;cursor:text;line-height:normal}:where(.tbw)>input{flex:none;margin:0;padding:0;border:0;border-radius:0;background:transparent;color:inherit;font:inherit;text-align:inherit}\n");
        var end = placed == "tbe" ? Rule(context, "tbe", ".tbe{justify-content:flex-end}\n") : null;
        context.Plan.Literal("<label");
        context.Root(box, CssValues.Join("tbw", CssValues.Join(end, look.Classes)), look.Style, attributes: false);
        context.Plan.Literal($"><input type=\"{type}\"");
        context.Attributes(box);
        context.Plan.Literal(" name=\"f");
        context.Field(box);
        context.Plan.Literal("\"" + ChangedFields.Delayed(box, TextBox.TextProperty));
        context.Invalid(box);
        var text = CssValues.Join(Sized(context, box), FieldLooks.Text(context, box));
        context.Plan.Literal(string.IsNullOrEmpty(text) ? string.Empty : $" class=\"{text}\"");
        Flags(context, box, box.PlaceholderText, box.MaxLength, TextBox.IsReadOnlyProperty);
        context.Plan.Literal(Forms.TextSelections.Mark(context.Plan, box));
        context.Plan.Literal(" value=\"");
        context.Plan.Value(box, TextBox.TextProperty);
        context.Plan.Literal("\"></label>");
    }

    public static void WriteMaskedTextBox(HtmlContext context, MaskedTextBox box, ParentKind parent)
    {
        var blank = (MaskedTextProvider)box.MaskProvider!.Clone();
        blank.Clear();
        var prompt = blank.ToDisplayString();
        RequireLiteral(context, box, MaskedTextBox.MaskProperty);
        var showsMask = string.IsNullOrEmpty(box.PlaceholderText);
        var mask = showsMask && CssValues.Brush(box.Foreground) is { } color ? Rule(context, "mk" + CssValues.Hash(color), $"input.mk{CssValues.Hash(color)}::placeholder{{color:{color}}}\n") : null;
        var classes = FieldLooks.Classes(context, box, parent, box, null, CssValues.Join(mask, Sized(context, box)));
        Open(context, box, "<input type=\"text\"", classes);
        Flags(context, box, showsMask ? prompt : box.PlaceholderText, box.MaxLength, TextBox.IsReadOnlyProperty);
        context.Plan.Literal($" pattern=\"{CssValues.Encode(MaskPatterns.Of(box.Mask!, box.Culture ?? CultureInfo.CurrentCulture))}\" value=\"");
        TextWriters.WriteValue(context, box, TextBox.TextProperty, Slots.FormatOf("except", prompt));
        context.Plan.Literal("\">");
    }

    public static void WriteNumericUpDown(HtmlContext context, NumericUpDown number, ParentKind parent)
    {
        RequireLiteral(context, number, NumericUpDown.IncrementProperty, NumericUpDown.FormatStringProperty);
        ThemeLooks.ExpandTemplates(number);
        var field = number.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() ?? new TextBox();
        var frame = new Frame(number.Background, number.BorderBrush, number.BorderThickness, number.CornerRadius, number.Padding);
        var text = NumberTexts.Typed(number);
        if (text)
        {
            SpinningNumbers.Write(context, number, parent, field, frame, Sized(context, number));
            return;
        }

        var spin = SpinClass(context, number.ShowButtonSpinner, number.Padding);
        Open(context, number, "<input type=\"number\"", FieldLooks.Classes(context, number, parent, field, frame, CssValues.Join(spin, Sized(context, number))));
        Limit(context, number, ("min", NumericUpDown.MinimumProperty), decimal.MinValue);
        Limit(context, number, ("max", NumericUpDown.MaximumProperty), decimal.MaxValue);
        context.Plan.Literal(number.Increment is > 0 and not 1 ? $" step=\"{Invariant(number.Increment)}\"" : " step=\"any\"");
        WriteFlags(context, number);
        context.Plan.Literal(ChangedFields.Checked(number, NumericUpDown.ValueProperty));
        context.Plan.Literal(" value=\"");
        TextWriters.WriteValue(context, number, NumericUpDown.ValueProperty, NumberTexts.Format(number));
        context.Plan.Literal("\">");
    }

    /// <summary>
    /// A number input's limit: the model's value through a slot when the page binds it (Lock's crew count, whose maximum is
    /// the boat's berths), so the plan writes each render's limit as Avalonia's box clamps to it; the literal value when it
    /// is set; nothing for Avalonia's default, which no number reaches.
    /// </summary>
    private static void Limit(HtmlContext context, NumericUpDown number, (string Name, StyledProperty<decimal> Property) limit, decimal none)
    {
        if (LocalBindings.IsBound(number, limit.Property))
        {
            context.Plan.Literal($" {limit.Name}=\"");
            TextWriters.WriteValue(context, number, limit.Property, Slots.FormatOf("invariant", null));
            context.Plan.Literal("\"");
            return;
        }

        var value = number.GetValue(limit.Property);
        context.Plan.Literal(value != none ? $" {limit.Name}=\"{Invariant(value)}\"" : string.Empty);
    }

    public static void WriteAutoCompleteBox(HtmlContext context, AutoCompleteBox box, ParentKind parent)
    {
        ThemeLooks.ExpandTemplates(box);
        var field = box.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() ?? new TextBox();
        var followed = context.Plan.PathOf(box, AutoCompleteBox.ItemsSourceProperty);
        var path = (LocalBindings.Of(box, AutoCompleteBox.ItemsSourceProperty) as IDescription)?.Description ?? followed;
        var items = (box.ItemsSource ?? Array.Empty<object>()).Cast<object?>().Select(PlanValues.Format).ToList();
        var list = "dl" + CssValues.Hash(path ?? string.Join('\n', items));
        Open(context, box, "<input type=\"text\"", FieldLooks.Classes(context, box, parent, field, null, null));
        context.Plan.Literal($" list=\"{list}\" data-aioros-suggest=\"{box.MinimumPrefixLength.ToString(CultureInfo.InvariantCulture)} {Suggested(box.FilterMode)}\"");
        context.Plan.Literal(ChangedFields.Delayed(box, AutoCompleteBox.TextProperty));
        Flags(context, box, box.PlaceholderText, box.MaxLength, null);
        context.Plan.Literal(" value=\"");
        context.Plan.Value(box, AutoCompleteBox.TextProperty);
        context.Plan.Literal("\">");
        context.Sheet.AddRule("acb", "input[list]::-webkit-calendar-picker-indicator{display:none!important}\n");
        if (context.Suggestions.TryGetValue(list, out var owner) && owner != box)
        {
            return;
        }

        context.Suggestions[list] = box;

        context.Plan.Literal($"<datalist id=\"{list}\">");
        WriteOptions(context, box, items);
        context.Plan.Literal("</datalist>");
    }

    /// <summary>
    /// How the page's script tells the suggestions are open, as Avalonia's box opens its drop-down once its text is
    /// <c>MinimumPrefixLength</c> long and its filter keeps an item: by its items' starts (<c>s</c>), anywhere in them
    /// (<c>c</c>), or every item (<c>n</c>); an Enter while they are open closes them and is handled, so it does not press
    /// the default button (<c>AutoCompleteBox.OnKeyDown</c>, TEXT-232).
    /// </summary>
    private static char Suggested(AutoCompleteFilterMode mode) => mode switch
    {
        AutoCompleteFilterMode.None => 'n',
        AutoCompleteFilterMode.StartsWith or AutoCompleteFilterMode.StartsWithCaseSensitive or AutoCompleteFilterMode.StartsWithOrdinal or AutoCompleteFilterMode.StartsWithOrdinalCaseSensitive => 's',
        _ => 'c',
    };

    private static void WriteOptions(HtmlContext context, AutoCompleteBox box, List<string> items)
    {
        if (context.Plan.Planning && context.Plan.BoundPath(box, AutoCompleteBox.ItemsSourceProperty) is { } bound)
        {
            var identity = Slots.FormatOf("identity");
            context.Plan.Add(new RepeatNode(PropertyPaths.Getter(bound), [new LiteralNode("<option value=\""), new ValueNode(Slots.Self.Getter, identity.Formatter) { Source = Slots.Self.Spec, FormatSpec = identity.Spec }, new LiteralNode("\">")]) { Source = SlotSpec.Bound(bound) });
        }
        else
        {
            context.Plan.Literal(string.Concat(items.Select(item => $"<option value=\"{CssValues.Encode(item)}\">")));
        }
    }

    /// <summary>
    /// The text a posted value gives a box holding <paramref name="held"/>: the box's own when the post leaves it out, or
    /// when it holds none and the post is empty, as a desktop box whose binding gave it <c>null</c> writes nothing back
    /// until the person types.
    /// </summary>
    public static string? Posted(string? held, string? value) => value is null || (held is null && value.Length == 0) ? held : value;

    public static void BindNumber(NumericUpDown number, string? value)
    {
        if (value is null)
        {
            return;
        }

        if (NumberTexts.Typed(number))
        {
            NumberTexts.Bind(number, value);
        }
        else if (value.Length == 0)
        {
            number.Value = null;
        }
        else if (decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
        {
            var clamped = Math.Clamp(parsed, number.Minimum, number.Maximum);
            number.Value = number.ClipValueToMinMax || clamped == parsed ? clamped : number.Value;
        }
    }

    private static void Open(HtmlContext context, Control control, string open, (string Classes, StringBuilder Style) look)
    {
        context.Plan.Literal(open);
        context.Attributes(control);
        context.Plan.Literal(" name=\"f");
        context.Field(control);
        context.Plan.Literal("\"" + (control is TextBox ? ChangedFields.Delayed(control, TextBox.TextProperty) : string.Empty));
        context.Invalid(control);
        context.Root(control, look.Classes, look.Style, attributes: false);
    }

    /// <summary>A number box's placeholder, read-only and disabled flags.</summary>
    public static void WriteFlags(HtmlContext context, NumericUpDown number) => Flags(context, number, number.PlaceholderText, 0, NumericUpDown.IsReadOnlyProperty);

    private static void Flags(HtmlContext context, Control control, string? placeholder, int maxLength, AvaloniaProperty<bool>? readOnly)
    {
        var hint = control is MaskedTextBox ? null : new[] { TextBox.PlaceholderTextProperty, NumericUpDown.PlaceholderTextProperty, AutoCompleteBox.PlaceholderTextProperty }.FirstOrDefault(property => LocalBindings.Of(control, property) is IDescription { Description: { } path } && !ElementBindings.Parse(path.TrimStart('!')).Success);
        RequireLiteral(context, control, [.. new AvaloniaProperty[] { TextBox.PlaceholderTextProperty, TextBox.MaxLengthProperty, NumericUpDown.PlaceholderTextProperty, AutoCompleteBox.PlaceholderTextProperty }.Where(property => property != hint)]);
        if (hint is not null)
        {
            context.Plan.Literal(" placeholder=\"");
            context.Plan.Value(control, hint);
            context.Plan.Literal("\"");
        }
        else
        {
            context.Plan.Literal(string.IsNullOrEmpty(placeholder) ? string.Empty : $" placeholder=\"{CssValues.Encode(placeholder)}\"");
        }

        context.Plan.Literal(maxLength > 0 ? string.Create(CultureInfo.InvariantCulture, $" maxlength=\"{maxLength}\"") : string.Empty);
        if (readOnly is not null && context.Plan.Planning && context.Plan.FlagPath(control, readOnly) is { } path)
        {
            var locked = path.StartsWith('!') ? Plans.Flags.Logical(path, fallback: false) : new Slot(PropertyPaths.Getter(path), SlotSpec.Bound(path));
            context.Plan.Add(new ConditionNode(locked.Getter, [new LiteralNode(" readonly")]) { Source = locked.Spec });
        }
        else if (readOnly is not null && control.GetValue(readOnly) is true)
        {
            context.Plan.Literal(" readonly");
        }

        context.Plan.Literal(control.IsEffectivelyEnabled ? string.Empty : " disabled");
    }

    private static void RequireLiteral(HtmlContext context, Control control, params AvaloniaProperty[] properties)
    {
        if (context.Plan.Planning && properties.FirstOrDefault(property => context.Plan.ReadsModel(control, property)) is { } bound)
        {
            context.Plan.Fail($"{control.GetType().Name}.{bound.Name} is bound");
        }
    }

    /// <summary>
    /// The class that sizes a field without a width of its own to its text or its placeholder, as Avalonia measures a text
    /// box, a masked one and a number box's text (TEXT-107), rather than at the browser's twenty characters; its width is
    /// <c>auto</c>, which <c>field-sizing</c> needs and the page's base style's <c>stretch</c> is not, so a field that is not
    /// stretched is as wide as its text and a stretched one still fills its slot (TEXT-237), a width the box's class sets winning.
    /// A field a container query gives a width of its own in another state only keeps the class in every state (LAYOUT-259).
    /// </summary>
    private static string? Sized(HtmlContext context, Control field) =>
        double.IsNaN(field.Width) || (context.Flags.Framed && context.Flags.Outputs.Elsewhere(field, static text => Variants.QueryOutputs.Classes(text).Contains(SizedClass)))
            ? Rule(context, SizedClass, "input.fs{field-sizing:content}input:where(.fs){width:auto}\n")
            : null;

    /// <summary>The class that sizes a field to its text.</summary>
    public const string SizedClass = "fs";

    private static string Rule(HtmlContext context, string name, string css)
    {
        context.Sheet.AddRule(name, css);
        return name;
    }

    private static string SpinClass(HtmlContext context, bool show, Thickness padding)
    {
        if (show)
        {
            var margin = $"-{CssValues.Px(padding.Top)} -{CssValues.Px(padding.Right)} -{CssValues.Px(padding.Bottom)} {CssValues.Px(padding.Right)}";
            var spin = "spn" + CssValues.Hash(margin);
            context.Sheet.AddRule(spin, $".{spin}::-webkit-inner-spin-button{{opacity:1;align-self:stretch;margin:{margin};width:24px;cursor:pointer}}\n");
            return spin;
        }

        context.Sheet.AddRule(NoSpin, $".{NoSpin}{{appearance:textfield}}.{NoSpin}::-webkit-inner-spin-button,.{NoSpin}::-webkit-outer-spin-button{{-webkit-appearance:none;margin:0}}\n");
        return NoSpin;
    }
}

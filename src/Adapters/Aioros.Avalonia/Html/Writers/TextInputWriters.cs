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

    /// <summary>
    /// Whether a one-line text box wraps its text: Fluent's <c>TextPresenter</c> wraps it by the box's <c>TextWrapping</c>
    /// whatever <c>AcceptsReturn</c> (<c>TextBox.xaml:165-181</c>), where an <c>&lt;input&gt;</c> holds one line, so it is
    /// written as a <c>&lt;textarea&gt;</c> marked as one line (<c>data-aioros-line</c>), which the page's script keeps to
    /// one as Avalonia's <c>TextBox</c> takes no line break when it does not accept returns (<c>TextBox.cs:1268-1290</c>,
    /// <c>:1696-1707</c>): Enter submits the form as an input's does, and a pasted or dropped text is cut at its first break.
    /// A password or a typed input keeps its <c>&lt;input&gt;</c>. Its lines start at the textarea's top, as the presenter
    /// does by the box's <c>VerticalContentAlignment</c> (<c>TextBox.xaml:181</c>) unless it is centered or at the bottom,
    /// where the box is framed as a one-line field is (TEXT-205).
    /// </summary>
    private static VerticalAlignment? Lined(VerticalAlignment alignment, bool framed) =>
        alignment is VerticalAlignment.Center or VerticalAlignment.Bottom ? alignment : framed ? VerticalAlignment.Top : null;

    /// <summary>Whether a one-line box a container query makes wrap in another state was written as a textarea there, which it is in every state, on one line where it does not wrap (LAYOUT-257).</summary>
    private static bool WrapsElsewhere(HtmlContext context, TextBox box) =>
        !box.AcceptsReturn && box.PasswordChar == '\0' && context.Flags.Framed && context.Flags.Outputs.Elsewhere(box, static text => text.Contains("<textarea", StringComparison.Ordinal));

    private static bool WrapsLine(TextBox box) =>
        box is { AcceptsReturn: false, TextWrapping: not TextWrapping.NoWrap, PasswordChar: '\0' } && Web.GetInputType(box) is null or "text";

    /// <summary>The input types of the HTML specification a text box may take (<c>a:Web.InputType</c>); any other is written <c>text</c>, as the browser reads an unknown type (TEXT-61).</summary>
    private static readonly System.Collections.Frozen.FrozenSet<string> TextTypes =
        System.Collections.Frozen.FrozenSet.Create(StringComparer.Ordinal, "text", "search", "email", "tel", "url", "password", "number", "date", "time", "datetime-local", "month", "week");

    public static void WriteTextBox(HtmlContext context, TextBox box, ParentKind parent)
    {
        var wraps = WrapsLine(box);
        if (box.AcceptsReturn || wraps || WrapsElsewhere(context, box))
        {
            WriteTextArea(context, box, parent, wraps);
            return;
        }

        var type = box.PasswordChar != '\0' ? "password" : Web.GetInputType(box) is { } typed && TextTypes.Contains(typed) ? typed : "text";
        var placed = FieldPlacements.Placed(context, box, box);
        Open(context, box, box, parent, null, $"<input type=\"{type}\"", Sized(context, box), placed);
        Flags(context, box, box.PlaceholderText, box.MaxLength, TextBox.IsReadOnlyProperty);
        context.Plan.Literal(Forms.TextSelections.Mark(context.Plan, box));
        context.Plan.Literal(" value=\"");
        context.Plan.Value(box, TextBox.TextProperty);
        context.Plan.Literal("\">");
        Close(context, placed);
    }

    private static void WriteTextArea(HtmlContext context, TextBox box, ParentKind parent, bool wraps)
    {
        var lines = box.AcceptsReturn ? null : Lined(box.VerticalContentAlignment, context.Flags.Framed);
        var flow = box.AcceptsReturn ? null : wraps ? "white-space:pre-wrap;" : "white-space:pre;";
        Open(context, box, box, parent, null, "<textarea", Rule(context, "ta", ".ta{field-sizing:content;resize:none}textarea:where(.ta){width:auto;padding:0}\n"), lines, flow);
        Flags(context, box, box.PlaceholderText, box.MaxLength, TextBox.IsReadOnlyProperty);
        context.Plan.Literal(Forms.TextSelections.Mark(context.Plan, box));
        context.Plan.Literal(!box.AcceptsReturn ? " data-aioros-line>" : box.TextWrapping == TextWrapping.NoWrap ? " wrap=\"off\">" : ">");
        context.Plan.Value(box, TextBox.TextProperty);
        context.Plan.Literal("</textarea>");
        Close(context, lines);
    }

    /// <summary>
    /// Opens a field: the <c>&lt;input&gt;</c> with the field's look; or, placed (TEXT-205), a <c>&lt;label&gt;</c> with its
    /// border, padding, height and states holding the <c>&lt;input&gt;</c> at the top, the middle (inside a container query,
    /// TEXT-245) or the bottom, as the template's
    /// <c>TextPresenter</c> sits in its border by its <c>VerticalContentAlignment</c>, the input keeping its text's classes.
    /// </summary>
    private static void Open(HtmlContext context, Control owner, TextBox field, ParentKind parent, Frame? frame, string open, string? classes, VerticalAlignment? placed, string? flow = null)
    {
        if (placed is null)
        {
            var look = FieldLooks.Classes(context, owner, parent, field, frame, classes);
            look.Style.Append(flow);
            context.Plan.Literal(open);
            Named(context, owner);
            context.Root(owner, look.Classes, look.Style, attributes: false);
            return;
        }

        var framed = FieldLooks.Classes(context, owner, parent, field, frame, null, framed: true);
        framed.Style.Append(flow);
        context.Sheet.AddRule("tbw", ":where(.tbw){display:flex;flex-direction:column;cursor:text;line-height:normal}:where(.tbw)>:is(input,textarea){flex:none;margin:0;padding:0;border:0;border-radius:0;background:transparent;color:inherit;font:inherit;text-align:inherit}:where(.tbw)>textarea{white-space:inherit}\n");
        var place = placed switch
        {
            VerticalAlignment.Bottom => Rule(context, "tbe", ".tbe{justify-content:flex-end}\n"),
            VerticalAlignment.Center => Rule(context, "tbc", ".tbc{justify-content:center}\n"),
            _ => Rule(context, "tbs", ".tbs{justify-content:flex-start}\n"),
        };
        context.Plan.Literal("<label");
        context.Root(owner, CssValues.Join("tbw", CssValues.Join(place, framed.Classes)), framed.Style, attributes: false);
        context.Plan.Literal(">" + open);
        Named(context, owner);
        var text = CssValues.Join(classes, FieldLooks.Text(context, field));
        context.Plan.Literal(string.IsNullOrEmpty(text) ? string.Empty : $" class=\"{text}\"");
    }

    private static void Close(HtmlContext context, VerticalAlignment? placed) => context.Plan.Literal(placed is null ? string.Empty : "</label>");

    public static void WriteMaskedTextBox(HtmlContext context, MaskedTextBox box, ParentKind parent)
    {
        var blank = (MaskedTextProvider)box.MaskProvider!.Clone();
        blank.Clear();
        var prompt = blank.ToDisplayString();
        RequireLiteral(context, box, MaskedTextBox.MaskProperty);
        var showsMask = string.IsNullOrEmpty(box.PlaceholderText);
        var mask = showsMask && CssValues.Brush(box.Foreground) is { } color ? Rule(context, "mk" + CssValues.Hash(color), $"input.mk{CssValues.Hash(color)}::placeholder{{color:{color}}}\n") : null;
        var placed = FieldPlacements.Placed(context, box, box);
        Open(context, box, box, parent, null, "<input type=\"text\"", CssValues.Join(mask, Sized(context, box)), placed);
        Flags(context, box, showsMask ? prompt : box.PlaceholderText, box.MaxLength, TextBox.IsReadOnlyProperty);
        context.Plan.Literal($" pattern=\"{CssValues.Encode(MaskPatterns.Of(box.Mask!, box.Culture ?? CultureInfo.CurrentCulture))}\" value=\"");
        TextWriters.WriteValue(context, box, TextBox.TextProperty, Slots.FormatOf("except", prompt));
        context.Plan.Literal("\">");
        Close(context, placed);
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

        var spin = SpinClass(context, number.ShowButtonSpinner, number.Padding, Spinners(number));
        Open(context, number, field, parent, frame, "<input type=\"number\"", CssValues.Join(CssValues.Join(spin, Sized(context, number)), NumberPlace(context, FieldPlacements.Placed(context, number, field, frame))), null);
        Limit(context, number, ("min", NumericUpDown.MinimumProperty), decimal.MinValue);
        Limit(context, number, ("max", NumericUpDown.MaximumProperty), decimal.MaxValue);
        context.Plan.Literal(number.Increment is > 0 and not 1 ? $" step=\"{Invariant(number.Increment)}\"" : " step=\"any\"");
        WriteFlags(context, number);
        context.Plan.Literal(ChangedFields.Checked(number, NumericUpDown.ValueProperty));
        context.Plan.Literal(" value=\"");
        TextWriters.WriteValue(context, number, NumericUpDown.ValueProperty, NumberTexts.Format(number));
        context.Plan.Literal("\">");
    }

    /// <summary>The width of a number box's spinner panel as Avalonia measures it (<c>PART_SpinnerPanel</c>), or 24 px where its template has none, never more than the room its own width or maximum leaves past its padding and border, which Avalonia squeezes its text into.</summary>
    private static double Spinners(NumericUpDown number)
    {
        if (number.GetVisualDescendants().OfType<StackPanel>().FirstOrDefault(panel => panel.Name == "PART_SpinnerPanel") is not { } panel)
        {
            return 24;
        }

        panel.Measure(Size.Infinity);
        var most = Math.Min(double.IsNaN(number.Width) ? double.PositiveInfinity : number.Width, number.MaxWidth);
        return Math.Min(panel.DesiredSize.Width, Math.Max(0, most - number.Padding.Left - number.Padding.Right - number.BorderThickness.Left - number.BorderThickness.Right));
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
        var placed = FieldPlacements.Placed(context, box, field);
        var detached = Detached(context, box, field, parent);
        Open(context, box, field, parent, null, "<input type=\"text\"", Sized(context, box), placed);
        context.Plan.Literal($" list=\"{list}\" data-aioros-suggest=\"{box.MinimumPrefixLength.ToString(CultureInfo.InvariantCulture)} {Suggested(box.FilterMode)}\"");
        context.Plan.Literal(ChangedFields.Delayed(box, AutoCompleteBox.TextProperty));
        Flags(context, box, box.PlaceholderText, box.MaxLength, null);
        context.Plan.Literal(" value=\"");
        context.Plan.Value(box, AutoCompleteBox.TextProperty);
        context.Plan.Literal("\">");
        Close(context, placed);
        if (detached)
        {
            context.Wrapped.Remove(box);
            context.Plan.Literal("</div>");
        }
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
    /// Opens the box's own element where its text box is not as large as the box: Fluent's template holds its
    /// <c>PART_TextBox</c> at the box's <c>Width</c> (<c>AutoCompleteBox.xaml:36-42</c>, a template binding that the box's
    /// limits do not reach) and at the text box's own <c>MinHeight</c> (<c>TextBox.xaml:105</c>), in a grid that centers
    /// it, so a box held wider or shorter by its limits draws a transparent box and the framed field centered in it, past
    /// its edges where it is larger. The box's element carries its whole box, the field its frame at the text box's size:
    /// its own width (<c>width:inherit</c> takes the box's width, set or bound, before its limits), or the box's. A box a
    /// container query gives such limits in another state keeps its element in every state, as a wrapper does (LAYOUT-257).
    /// </summary>
    private static bool Detached(HtmlContext context, AutoCompleteBox box, TextBox field, ParentKind parent)
    {
        var across = !double.IsNaN(box.Width) && (box.MinWidth > box.Width || box.MaxWidth < box.Width);
        var down = (double.IsNaN(box.Height) ? box.MaxHeight : Math.Min(box.Height, box.MaxHeight)) < field.MinHeight;
        var elsewhere = context.Flags.Framed && context.Flags.Outputs.Elsewhere(box, static text => text.StartsWith("<div class=\"acw", StringComparison.Ordinal));
        if (context.Wrapped.Contains(box) || !(across || down || elsewhere))
        {
            return false;
        }

        var outer = BoundStyles.Strip(context.OuterBox(box, parent), BoundStyles.Outer(BoundStyles.Slots(box), outer: true));
        context.Sheet.AddRule("acw", ":where(.acw){display:flex;flex-direction:column;justify-content:center;align-items:center}.acw>:first-child{flex:1 0 auto;width:inherit}.acs{align-items:stretch}\n");
        context.Plan.Literal($"<div class=\"{CssValues.Join(context.Sheet.Class("acw", outer), double.IsNaN(box.Width) ? "acs" : null)}\"");
        context.OuterStyle(box);
        context.Plan.Literal(">");
        context.Wrapped.Add(box);
        return true;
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

    private static void Named(HtmlContext context, Control control)
    {
        context.Attributes(control);
        context.Plan.Literal(" name=\"f");
        context.Field(control);
        context.Plan.Literal("\"" + (control is TextBox ? ChangedFields.Delayed(control, TextBox.TextProperty) : string.Empty));
        context.Invalid(control);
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
    /// box, a masked one, a number box's text (TEXT-107) and an auto complete box's text box (TEXT-246), rather than at the
    /// browser's twenty characters; its width is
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

    /// <summary>
    /// The class that places a number box's line at the top, the middle (inside a container query, TEXT-245) or the bottom
    /// of its box (TEXT-243): the number input's text
    /// field (<c>::-webkit-textfield-decoration-container</c>), which holds its text and its spin button, filled to the
    /// input's height and its text aligned there, so the spinner keeps the box's full height.
    /// </summary>
    private static string? NumberPlace(HtmlContext context, VerticalAlignment? placed) => placed switch
    {
        VerticalAlignment.Top => Rule(context, "nut", "input.nut::-webkit-textfield-decoration-container{height:100%;align-items:flex-start}\n"),
        VerticalAlignment.Bottom => Rule(context, "nub", "input.nub::-webkit-textfield-decoration-container{height:100%;align-items:flex-end}\n"),
        VerticalAlignment.Center => Rule(context, "nuc", "input.nuc::-webkit-textfield-decoration-container{height:100%;align-items:center}\n"),
        _ => null,
    };

    /// <summary>
    /// The class of a number input's spin button: shown, it is as wide as the template's spinner panel, Fluent's two
    /// <c>RepeatButton</c>s of <c>MinWidth="34"</c> side by side (<c>ButtonSpinner.xaml:95-127</c>), placed over the input's
    /// padding at its end, the left in a right-to-left page as Avalonia mirrors the template, which keeps its room over the padding a state's class writes, so the input is as wide as Avalonia
    /// measures the box with its text and its spinner (TEXT-247); CSS's <c>field-sizing:content</c> counts the padding but
    /// not a spin button in the flow.
    /// </summary>
    private static string SpinClass(HtmlContext context, bool show, Thickness padding, double spinners)
    {
        if (show)
        {
            var spin = "spn" + CssValues.Hash(CssValues.Px(padding.Right) + "|" + CssValues.Px(spinners));
            context.Sheet.AddRule(spin, $":where(.{spin}){{position:relative}}input.{spin}.{spin}{{padding-inline-end:{CssValues.Px(padding.Right + spinners)}}}.{spin}::-webkit-inner-spin-button{{opacity:1;position:absolute;top:0;inset-inline-end:0;bottom:0;height:auto;margin:0;width:{CssValues.Px(spinners)};cursor:pointer}}\n");
            return spin;
        }

        context.Sheet.AddRule(NoSpin, $".{NoSpin}{{appearance:textfield}}.{NoSpin}::-webkit-inner-spin-button,.{NoSpin}::-webkit-outer-spin-button{{-webkit-appearance:none;margin:0}}\n");
        return NoSpin;
    }
}

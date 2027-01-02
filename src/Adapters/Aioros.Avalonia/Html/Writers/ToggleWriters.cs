using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

internal static class ToggleWriters
{
    private const string CheckGlyph = "<svg viewBox=\"0 0 16 16\" width=\"12\" height=\"12\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.7\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M2.5 8.5l3.5 3.5 7.5-8\"/></svg>";
    private const string SquareGlyph = "<svg viewBox=\"0 0 16 16\" width=\"8\" height=\"8\" fill=\"currentColor\"><rect width=\"16\" height=\"16\"/></svg>";

    public static void WriteToggleButton(HtmlContext context, ToggleButton toggle, ParentKind parent)
    {
        if (ChoiceCards.Card(toggle) is { } card)
        {
            ChoiceCards.Write(context, toggle, parent, card, look => WriteCardCheck(context, toggle, look));
            return;
        }

        var resting = toggle.Content is Control ? StateStyles.RegisterToggleContent(context, toggle) : null;
        try
        {
            WriteToggle(context, toggle, parent);
        }
        finally
        {
            resting?.Dispose();
        }
    }

    private static void WriteToggle(HtmlContext context, ToggleButton toggle, ParentKind parent)
    {
        var (style, own) = StateLooks.OwnStyle(toggle, ToggleLooks.States(toggle), () =>
        {
            var box = context.Box(toggle, parent);
            BoxStyles.Font(box, toggle.FontSize, toggle.FontWeight, null);
            return box;
        });
        var look = ToggleLooks.Of(context, toggle);
        style.Append(look?.Css ?? ToggleStyle(toggle, context.MinHeight(toggle)));
        style.Append(OneLineTexts.Of(toggle));
        style.Append(Presses(toggle) ? "position:relative;" : string.Empty);
        var nested = Nested(toggle);
        context.Plan.Literal(nested ? "<span" : "<label");
        context.Root(toggle, CssValues.Join(look?.States ?? ToggleStates(context, toggle, "ToggleButton"), own is null ? null : context.Sheet.Rules(own.Rules.Select(static rule => (rule.Selector, string.Concat(rule.Rule.Select(static entry => $"{entry.Key}:{entry.Value};")))))), style, attributes: false);
        context.Plan.Literal(">");
        if (Presses(toggle))
        {
            WriteCommandCheck(context, toggle);
        }
        else
        {
            WriteHiddenCheck(context, toggle, ToggleButton.IsCheckedProperty, covers: nested);
        }

        if (toggle.Content is Control)
        {
            WriteContent(context, toggle, toggle.Content);
        }
        else
        {
            context.Content(toggle);
        }

        context.Plan.Literal(nested ? "</span>" : "</label>");
    }

    /// <summary>
    /// Whether a press of the toggle runs something on the server, so it is posted: its command, or a <c>Click</c> the
    /// page's code handles (a site of kind <c>l</c>), which Avalonia's click raises after it flips the toggle
    /// (<c>ToggleButton.OnClick</c>) (BUTTONS-337).
    /// </summary>
    public static bool Presses(ToggleButton toggle) => toggle.Command is not null || Events.HandledEvents.Calls(toggle, Events.HandledEvents.Clicked);

    /// <summary>
    /// Whether the toggle is written inside another label (a list item's, a toggle's), which HTML forbids a label in: it is
    /// then a box whose check box covers it, so a press on it checks the box, and the label around it, whose activation a
    /// press on its interactive content does not run, leaves its own control alone, as Avalonia's inner toggle takes the press.
    /// </summary>
    private static bool Nested(Control toggle) =>
        toggle.GetVisualAncestors().Any(static ancestor => ancestor is ListBoxItem or ToggleButton or TabStripItem);

    /// <summary>
    /// A toggle's content, written in its presenter as an item's (<see cref="HtmlContext.WriteInItem"/>): a text that sets
    /// no foreground of its own takes the toggle's color, so its checked look colors it as Avalonia's inherited foreground does.
    /// </summary>
    /// <summary>
    /// A button's content its own presenter shows: a text bound to the model (<c>Content="{Binding}"</c> in an item
    /// template, a split button's <c>Content="{Binding DownloadText}"</c>) as the slot of its binding, as Avalonia's
    /// presenter shows the text; any other content as it is.
    /// </summary>
    public static void BoundContent(HtmlContext context, ContentControl owner)
    {
        if (context.Plan.Planning && owner.Content is null or string && owner.ContentTemplate is null && LocalBindings.IsBound(owner, ContentControl.ContentProperty))
        {
            context.Plan.Value(owner, ContentControl.ContentProperty);
            return;
        }

        context.Content(owner.Content);
    }

    public static void WriteContent(HtmlContext context, Control owner, object? content)
    {
        if (content is Control control && ItemParts.Presenter(owner, "PART_ContentPresenter") is { } presenter)
        {
            context.WriteInItem(presenter, control, ParentKind.Row);
        }
        else
        {
            context.Content(content);
        }
    }

    public static string ToggleStyle(TemplatedControl toggle, double minHeight)
    {
        var style = new StringBuilder();
        BoxStyles.Fill(style, toggle.Background, toggle.BorderBrush, toggle.BorderThickness, toggle.CornerRadius, toggle.Padding);
        if (CssValues.Brush(toggle.Foreground) is { } foreground)
        {
            style.Append(CultureInfo.InvariantCulture, $"color:{foreground};");
        }

        style.Append(minHeight > 0 ? $"min-height:{CssValues.Px(minHeight)};" : string.Empty);
        style.Append("position:relative;display:inline-flex;align-items:center;cursor:pointer;user-select:none;");
        return style.ToString();
    }

    public static string ToggleStates(HtmlContext context, Control toggle, string prefix)
    {
        string Paint(string state) =>
            string.Concat(
                Declaration("background", ThemeResources.Paint(toggle, $"{prefix}Background{state}")),
                Declaration("border-color", ThemeResources.Paint(toggle, $"{prefix}BorderBrush{state}")),
                Declaration("color", ThemeResources.Paint(toggle, $"{prefix}Foreground{state}")));
        var on = ":has(>input:checked)";
        var rules = toggle.IsEffectivelyEnabled
            ? new[] { (":hover", Paint("PointerOver")), (":active", Paint("Pressed")), (on, Paint("Checked")), (on + ":hover", Paint("CheckedPointerOver")), (on + ":active", Paint("CheckedPressed")) }
            : [(string.Empty, Paint("Disabled")), (on, Paint("CheckedDisabled"))];
        var name = "tg" + CssValues.Hash(string.Concat(rules.Select(rule => rule.Item1 + rule.Item2)));
        var css = new StringBuilder();
        foreach (var (selector, rule) in rules)
        {
            css.Append(CultureInfo.InvariantCulture, $".{name}.{name}{selector}{{{rule}}}");
        }

        css.Append(CultureInfo.InvariantCulture, $".{name}:has(>input:focus-visible){{outline:2px solid;{FocusRings.Inside}}}\n");
        context.Sheet.AddRule(name, css.ToString());
        return name;
    }

    public static void WriteHiddenCheck(HtmlContext context, Control toggle, AvaloniaProperty property, bool covers = false)
    {
        AddHidden(context);
        var hidden = covers ? "vh vc" : "vh";
        if (covers)
        {
            context.Sheet.AddRule("vc", ".vh.vc{inset:0;width:100%;height:100%;pointer-events:auto;cursor:pointer}\n");
        }

        context.Plan.Literal("<input type=\"checkbox\"");
        context.Attributes(toggle);
        context.Plan.Literal(" name=\"f");
        context.Field(toggle);
        context.Plan.Literal("\" value=\"on\"");
        context.Plan.Literal(ChangedFields.Checked(toggle, property));
        Condition(context, toggle, property, "true", " checked");
        context.Plan.Literal(toggle.IsEffectivelyEnabled ? $" class=\"{hidden}\">" : $" class=\"{hidden}\" disabled>");
    }

    /// <summary>
    /// A toggle with a command or a handled click: its checked state shown by a check box the visitor does not reach,
    /// posted as its field when no binding holds it, and a submit button over the toggle that posts its press, which flips
    /// it and runs its command as Avalonia's click does, so a state bound one way follows the model the command changes
    /// (BUTTONS-303) and a state of its own flips from what it was (BUTTONS-337).
    /// </summary>
    private static void WriteCommandCheck(HtmlContext context, ToggleButton toggle)
    {
        AddHidden(context);
        context.Sheet.AddRule("vc", ".vh.vc{inset:0;width:100%;height:100%;pointer-events:auto;cursor:pointer}\n");
        context.Plan.Literal("<input type=\"checkbox\" tabindex=\"-1\" aria-hidden=\"true\"");
        if (!LocalBindings.HasBinding(toggle, ToggleButton.IsCheckedProperty))
        {
            context.Plan.Literal(" name=\"f");
            context.Field(toggle);
            context.Plan.Literal("\" value=\"on\"");
        }

        Condition(context, toggle, ToggleButton.IsCheckedProperty, "true", " checked");
        context.Plan.Literal(" class=\"vh\"><button type=\"submit\" name=\"_btn\" value=\"");
        context.Button(toggle);
        context.Plan.Literal("|");
        context.Plan.Value(toggle, Button.CommandParameterProperty, ValueFormat.Parameter);
        context.Plan.Literal("\"");
        Condition(context, toggle, ToggleButton.IsCheckedProperty, "true", " aria-pressed=\"true\"");
        context.Attributes(toggle);
        context.Plan.Literal(HotKeys.Attributes(toggle));
        context.Plan.Literal(toggle.IsEffectivelyEnabled ? " class=\"vh vc\"></button>" : " class=\"vh vc\" disabled></button>");
    }

    /// <summary>A drawn toggle's checkbox, with the attributes its card places it by (BUTTONS-145).</summary>
    private static void WriteCardCheck(HtmlContext context, ToggleButton toggle, string attributes)
    {
        context.Plan.Literal("<input type=\"checkbox\"");
        context.Attributes(toggle);
        context.Plan.Literal(" name=\"f");
        context.Field(toggle);
        context.Plan.Literal("\" value=\"on\"");
        context.Plan.Literal(ChangedFields.Checked(toggle, ToggleButton.IsCheckedProperty));
        Condition(context, toggle, ToggleButton.IsCheckedProperty, "true", " checked");
        context.Plan.Literal(attributes + (toggle.IsEffectivelyEnabled ? ">" : " disabled>"));
    }

    public static void Condition(HtmlContext context, AvaloniaObject control, AvaloniaProperty property, string test, string text)
    {
        if (context.Plan.Planning && test == "true" && BoundConverters.Of(context.Plan, control, property) is { } converted)
        {
            context.Plan.Add(new ConditionNode(converted.Getter, [new LiteralNode(text)]) { Source = converted.Spec });
        }
        else if (NegatedStates.Write(context, control, property, text, test))
        {
            return;
        }
        else if (context.Plan.Planning && context.Plan.BoundPath(control, property) is { } path)
        {
            var slot = Slots.Test(path, test);
            context.Plan.Add(new ConditionNode(slot.Getter, [new LiteralNode(text)]) { Source = slot.Spec });
        }
        else if (Slots.Check(test, control.GetValue(property)))
        {
            context.Plan.Literal(text);
        }
    }

    public static void WriteRadioButton(HtmlContext context, RadioButton radio, ParentKind parent)
    {
        if (ChoiceCards.Card(radio) is { } card)
        {
            ChoiceCards.Write(context, radio, parent, card, look => WriteRadioInput(context, radio, look));
            return;
        }

        var (style, own) = StateLooks.OwnStyle(radio, MarkLooks.States(radio, "input"), () =>
        {
            var box = context.Box(radio, parent);
            BoxStyles.Font(box, radio.FontSize, radio.FontWeight, radio.Foreground);
            return MarkLooks.Frame(radio, box);
        });
        var mark = MarkLooks.Class(context, radio, style, own: own, content: ContentPlacements.Of(radio));
        style.Append(mark is null ? string.Empty : MarkLooks.Padding(radio));
        if (mark is null)
        {
            style.Append(radio.IsEffectivelyEnabled ? string.Empty : $"color:{ThemeResources.Paint(radio, "RadioButtonForegroundDisabled") ?? "GrayText"};");
            style.Append("display:flex;flex-direction:row;" + ContentPlacements.Items(radio, "align-items:center;") + "gap:8px;cursor:pointer;");
        }

        style.Append(mark is not null ? string.Empty : context.MinHeight(radio) > 0 ? $"min-height:{CssValues.Px(context.MinHeight(radio))};" : "min-height:32px;");
        style.Append(Presses(radio) ? "position:relative;" : string.Empty);
        context.Plan.Literal("<label");
        context.Root(radio, mark, style, attributes: false);
        context.Plan.Literal(">");
        var look = mark is null ? $" class=\"{RadioLook(context, radio)}\"" : string.Empty;
        if (!Presses(radio))
        {
            WriteRadioInput(context, radio, look);
        }
        else
        {
            WriteCommandRadio(context, radio, look);
        }

        OneLineTexts.Write(context, ItemLooks.Part<ContentPresenter>(radio, "PART_ContentPresenter"), radio.Content, () => BoundContent(context, radio));
        context.Plan.Literal("</label>");
    }

    /// <summary>
    /// A radio button with a command: its checked state on a radio the visitor does not reach, and a submit button over it
    /// that posts its press, which checks it and runs its command as Avalonia's click does (<c>RadioButton.Toggle</c>
    /// never unchecks it), so a state bound one way follows the model the command changes, as a toggle's (BUTTONS-303).
    /// </summary>
    private static void WriteCommandRadio(HtmlContext context, RadioButton radio, string look)
    {
        AddHidden(context);
        context.Sheet.AddRule("vc", ".vh.vc{inset:0;width:100%;height:100%;pointer-events:auto;cursor:pointer}\n");
        context.Plan.Literal("<input type=\"radio\" tabindex=\"-1\" aria-hidden=\"true\"");
        Condition(context, radio, ToggleButton.IsCheckedProperty, "true", " checked");
        context.Plan.Literal(look + "><button type=\"submit\" name=\"_btn\" role=\"radio\" value=\"");
        context.Button(radio);
        context.Plan.Literal("|");
        context.Plan.Value(radio, Button.CommandParameterProperty, ValueFormat.Parameter);
        context.Plan.Literal("\"");
        Condition(context, radio, ToggleButton.IsCheckedProperty, "true", " aria-checked=\"true\"");
        context.Attributes(radio);
        context.Plan.Literal(HotKeys.Attributes(radio));
        context.Plan.Literal(radio.IsEffectivelyEnabled ? " class=\"vh vc\"></button>" : " class=\"vh vc\" disabled></button>");
    }

    /// <summary>A radio button's native input: its group's field, its position as its value, its hot key as a page shortcut, then <paramref name="look"/>.</summary>
    private static void WriteRadioInput(HtmlContext context, RadioButton radio, string look)
    {
        var group = RadioGroup(radio);
        context.Plan.Literal("<input type=\"radio\"");
        context.Attributes(radio);
        context.Plan.Literal(HotKeys.Attributes(radio));
        context.Plan.Literal(" name=\"f");
        if (radio.GroupName is { } shared && InListItem(radio))
        {
            WriteListedRadio(context, radio, group.FirstOrDefault(context.Fields.Contains) is { } leader && !ReferenceEquals(leader, radio), "group:" + shared);
        }
        else
        {
            var leader = group.FirstOrDefault(context.Fields.Contains);
            if (leader is null || ReferenceEquals(leader, radio))
            {
                context.Field(radio, GroupKey(radio));
            }
            else
            {
                context.Fields.Member(leader, radio);
                context.Plan.Add(new SameIdNode(GroupKey(leader)));
            }

            context.Plan.Literal($"\" value=\"{group.IndexOf(radio).ToString(CultureInfo.InvariantCulture)}\"");
        }

        context.Plan.Literal(ChangedFields.Checked(radio));
        Condition(context, radio, ToggleButton.IsCheckedProperty, "true", " checked");
        context.Plan.Literal(look);
        context.Plan.Literal(radio.IsEffectivelyEnabled ? ">" : " disabled>");
    }

    /// <summary>
    /// A radio of a group whose members a list's items hold: the group's field, named after the first member written
    /// and its item, and the member's position among those written, so an item template planned once writes each item's
    /// radio as Avalonia's render does (Gridlock's sheet tabs).
    /// </summary>
    private static void WriteListedRadio(HtmlContext context, RadioButton radio, bool led, string key)
    {
        var fixedId = led ? null : context.Fields.Add(radio);
        context.Plan.Add(new IdNode { Field = Forms.FieldSpecs.Of(context.Plan, radio), Key = key, Shared = true, Fixed = fixedId, Optional = Forms.FieldSpecs.Optional(radio), Overlaid = context.Opener is not null, Overlay = context.Plan.Overlay });
        context.Plan.Literal("\" value=\"");
        context.Plan.Add(new GroupPositionNode(key));
        context.Plan.Literal("\"");
    }

    private static bool InListItem(Control control) =>
        control.GetVisualAncestors().OfType<Control>().Any(static ancestor => ancestor.GetVisualParent() is Panel { IsItemsHost: true });

    private static string GroupKey(RadioButton leader) => "radio" + RuntimeHelpers.GetHashCode(leader).ToString(CultureInfo.InvariantCulture);

    public static List<RadioButton> RadioGroup(RadioButton radio)
    {
        if (radio.GroupName is { } name)
        {
            var root = radio.GetVisualAncestors().LastOrDefault() ?? radio;
            return [.. root.GetVisualDescendants().OfType<RadioButton>().Where(member => member.GroupName == name)];
        }

        return radio.GetLogicalParent() is { } parent
            ? [.. parent.GetLogicalChildren().OfType<RadioButton>().Where(member => member.GroupName is null)]
            : [radio];
    }

    public static void BindRadio(RadioButton radio, string? value)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
        {
            return;
        }

        var group = RadioGroup(radio);
        if (index >= group.Count || (group.Exists(Forms.FieldSpecs.WritesBack) ? !group[index].IsEffectivelyEnabled : !radio.IsEffectivelyEnabled))
        {
            return;
        }

        for (var position = 0; position < group.Count; position++)
        {
            group[position].IsChecked = position == index;
        }
    }

    /// <summary>
    /// The opening of a toggle switch's header: a text Fluent's header presenter shows on one line stays on one line, no
    /// wider than the switch and clipped there, as its <c>TextBlock</c> clips to its own bounds (BUTTONS-354).
    /// </summary>
    private static string SwitchHeader(HtmlContext context, ToggleSwitch toggle)
    {
        if (!OneLineTexts.Writes(toggle))
        {
            return "<span>";
        }

        context.Sheet.AddRule("tsh", ".tsh{white-space:pre;overflow:clip;max-width:100%}\n");
        return "<span class=\"tsh\">";
    }

    public static void WriteToggleSwitch(HtmlContext context, ToggleSwitch toggle, ParentKind parent)
    {
        var (style, own) = StateLooks.OwnStyle(toggle, MarkLooks.States(toggle, ".tsr>input"), () =>
        {
            var box = context.Box(toggle, parent);
            BoxStyles.Font(box, toggle.FontSize, toggle.FontWeight, toggle.Foreground);
            return box;
        });
        var mark = MarkLooks.Class(context, toggle, style, target: ">.tsr>input", input: ".tsr>input", own: own, beside: ">.tsr>:is(.off,.on)");
        style.Append(mark is null ? "display:inline-flex;flex-direction:column;align-items:flex-start;cursor:pointer;user-select:none;" : string.Empty);
        style.Append(ContentPlacements.Of(toggle, "PART_OnContentPresenter") is { } beside ? $"--aioros-beside:{beside};" : string.Empty);
        context.Plan.Literal("<label");
        context.Root(toggle, mark ?? SwitchLook(context, toggle), style, attributes: false);
        context.Plan.Literal(">");
        if (toggle.Content is not null && (mark is null || MarkLooks.ContentFirst(toggle)))
        {
            context.Plan.Literal(SwitchHeader(context, toggle));
            BoundContent(context, toggle);
            context.Plan.Literal("</span>");
        }

        context.Sheet.AddRule("tsr", ".tsr{display:grid;grid-auto-flow:column;justify-content:start;align-items:center;column-gap:12px}.tsr>.off,.tsr>.on{grid-area:1/2;align-self:var(--aioros-beside,auto)}.tsr>input:checked~.off,.tsr>input:not(:checked)~.on{visibility:hidden}\n");
        context.Plan.Literal("<span class=\"tsr\"><input type=\"checkbox\" role=\"switch\"");
        context.Attributes(toggle);
        context.Plan.Literal(" name=\"f");
        context.Field(toggle);
        context.Plan.Literal("\" value=\"on\"");
        context.Plan.Literal(ChangedFields.Checked(toggle));
        context.Invalid(toggle);
        Condition(context, toggle, ToggleButton.IsCheckedProperty, "true", " checked");
        context.Plan.Literal(toggle.IsEffectivelyEnabled ? ">" : " disabled>");
        if (toggle.OffContent is not null || toggle.OnContent is not null)
        {
            context.Plan.Literal("<span class=\"off\">");
            context.Content(toggle.OffContent);
            context.Plan.Literal("</span><span class=\"on\">");
            context.Content(toggle.OnContent);
            context.Plan.Literal("</span>");
        }

        context.Plan.Literal("</span>");
        if (toggle.Content is not null && mark is not null && !MarkLooks.ContentFirst(toggle))
        {
            context.Plan.Literal("<span>");
            BoundContent(context, toggle);
            context.Plan.Literal("</span>");
        }

        context.Plan.Literal("</label>");
    }

    public static void WriteThreeState(HtmlContext context, CheckBox check, ParentKind parent)
    {
        var (style, own) = StateLooks.OwnStyle(check, OwnThreeStates(check), () =>
        {
            var box = context.Box(check, parent);
            BoxStyles.Font(box, check.FontSize, check.FontWeight, check.Foreground);
            return box;
        });
        context.Sheet.AddRule("tri", ".tri>label{display:none;position:relative;flex-direction:row;cursor:pointer;user-select:none}.tri:not(.trm)>label{align-items:center;gap:8px;min-height:32px}"
            + ".tri:has(input[value=false]:checked)>.u3,.tri:has(input[value=true]:checked)>.c3,.tri:has(input[value=null]:checked)>.i3{display:flex}"
            + ".tri:not(.trm) .box{width:20px;height:20px;flex:0 0 20px;display:flex;align-items:center;justify-content:center;border:1px solid;border-radius:4px}"
            + $".tri:not(.trm):has(input:focus-visible){{outline:2px solid;{FocusRings.Inside}}}\n");
        AddHidden(context);
        var labelStyle = new StringBuilder();
        var mark = MarkLooks.Class(context, check, labelStyle, target: ">.box", states: ThreeStates(check), content: ContentPlacements.Of(check));
        labelStyle.Append(mark is null ? string.Empty : "flex:1 1 auto;");
        style.Append(mark is null ? string.Empty : "display:flex;flex-direction:column;");
        var label = mark is null ? string.Empty : " " + context.Sheet.Class(mark, labelStyle);
        context.Plan.Literal("<div");
        var classes = mark is null ? CssValues.Join("tri", BoxLook(context, check)) : "tri trm";
        context.Root(check, own is null ? classes : CssValues.Join(classes, context.Sheet.Rules(own.Rules.Select(static rule => (rule.Selector, string.Concat(rule.Rule.Select(static entry => $"{entry.Key}:{entry.Value};")))))), style);
        context.Plan.Literal(">");
        var disabled = check.IsEffectivelyEnabled ? string.Empty : " disabled";
        (string Label, string Value, string Glyph, string Current)[] states =
        [
            ("u3", "true", string.Empty, "true"),
            ("c3", "null", mark is null ? CheckGlyph : string.Empty, "null"),
            ("i3", "false", mark is null ? SquareGlyph : string.Empty, "false"),
        ];
        var first = true;
        foreach (var (name, value, glyph, current) in states)
        {
            context.Plan.Literal($"<label class=\"{name}{label}\"><input type=\"radio\" name=\"f");
            if (first)
            {
                context.Field(check);
                first = false;
            }
            else
            {
                context.Plan.Add(SameIdNode.Instance);
            }

            context.Plan.Literal($"\" value=\"{value}\"{ChangedFields.Checked(check)}");
            Condition(context, check, ToggleButton.IsCheckedProperty, current, " checked");
            context.Plan.Literal($" class=\"vh\"{disabled}><span class=\"box\">{glyph}</span>");
            BoundContent(context, check);
            context.Plan.Literal("</label>");
        }

        context.Plan.Literal("</div>");
    }

    /// <summary>The states of a three-state check box's own element, which holds its three labels: the value its checked radio stands for, and the pointer over it.</summary>
    private static List<WebState> OwnThreeStates(CheckBox check)
    {
        List<WebState> values = [new(":checked", ":has(input[value=true]:checked)"), new(":indeterminate", ":has(input[value=null]:checked)")];
        return check.IsEffectivelyEnabled ? [new(":pointerover", ":hover"), new(":pressed", ":active"), .. values] : values;
    }

    /// <summary>The states of a three-state check box: each of its labels shows one of its values, unchecked, checked (<c>c3</c>) or indeterminate (<c>i3</c>).</summary>
    private static List<WebState> ThreeStates(CheckBox check) => check.IsEffectivelyEnabled
        ? [new(":pointerover", ":hover"), new(":pressed", ":active"), new(":checked", ".c3"), new(":indeterminate", ".i3"), new(":focus-visible", ":has(>input:focus-visible)")]
        : [new(":checked", ".c3"), new(":indeterminate", ".i3")];

    public static void BindCheckBox(CheckBox check, string? value)
    {
        if (!check.IsEffectivelyEnabled)
        {
            return;
        }

        if (!check.IsThreeState)
        {
            check.IsChecked = value is null && check.IsChecked is null ? null : value is not null;
            return;
        }

        check.IsChecked = value switch
        {
            "true" => true,
            "false" => false,
            "null" => null,
            _ => check.IsChecked,
        };
    }

    public static void AddHidden(HtmlContext context) =>
        context.Sheet.AddRule("vh", ".vh{position:absolute;opacity:0;width:1px;height:1px;margin:0;padding:0;border:0;pointer-events:none}\n");

    private static string Declaration(string property, string? value) => value is null ? string.Empty : $"{property}:{value};";

    private static string RadioLook(HtmlContext context, RadioButton radio)
    {
        string Paint(string part, string state) => ThemeResources.Paint(radio, $"RadioButton{part}{state}") ?? "transparent";
        string Ring(string state) =>
            $"border-color:{Paint("OuterEllipseCheckedStroke", state)};background:{Paint("CheckGlyphFill", state)};box-shadow:inset 0 0 0 5px {Paint("OuterEllipseCheckedFill", state)}";
        var css = new StringBuilder();
        var states = radio.IsEffectivelyEnabled ? new[] { (string.Empty, string.Empty), (":hover", "PointerOver"), (":active", "Pressed") } : [(string.Empty, "Disabled")];
        var name = "rb" + CssValues.Hash(string.Concat(states.Select(state => Paint("OuterEllipseStroke", state.Item2) + Ring(state.Item2))));
        css.Append(CultureInfo.InvariantCulture, $".{name}{{appearance:none;width:20px;height:20px;flex:0 0 20px;margin:0;align-self:center;border:1px solid;border-radius:50%;cursor:pointer}}");
        foreach (var (selector, state) in states)
        {
            css.Append(CultureInfo.InvariantCulture, $".{name}{selector}{{border-color:{Paint("OuterEllipseStroke", state)};background:{Paint("OuterEllipseFill", state)}}}");
            css.Append(CultureInfo.InvariantCulture, $".{name}:checked{selector}{{{Ring(state)}}}");
        }

        css.Append(CultureInfo.InvariantCulture, $":has(>.{name}:focus-visible){{outline:2px solid;{FocusRings.Inside}}}\n");
        context.Sheet.AddRule(name, css.ToString());
        return name;
    }

    private static string SwitchLook(HtmlContext context, ToggleSwitch toggle)
    {
        string Paint(string key) => ThemeResources.Paint(toggle, "ToggleSwitch" + key) ?? "transparent";
        string Track(string state, bool on) => on
            ? $"background-color:{Paint("FillOn" + state)};border-color:{Paint("FillOn" + state)};background-image:radial-gradient(circle,{Paint("KnobFillOn" + state)} 5px,transparent 5.5px);background-position:20px 0;"
            : $"background-color:{Paint("FillOff" + state)};border-color:{Paint("StrokeOff" + state)};background-image:radial-gradient(circle,{Paint("KnobFillOff" + state)} 5px,transparent 5.5px);";
        var states = toggle.IsEffectivelyEnabled ? new[] { (string.Empty, string.Empty), (":hover", "PointerOver"), (":active", "Pressed") } : [(string.Empty, "Disabled")];
        var name = "ts" + CssValues.Hash(string.Concat(states.Select(state => Track(state.Item2, false) + Track(state.Item2, true))));
        var css = new StringBuilder();
        css.Append(CultureInfo.InvariantCulture, $".{name}>span:first-child:not(:last-child){{margin-bottom:6px}}");
        css.Append(CultureInfo.InvariantCulture, $".{name} .tsr{{display:flex;flex-direction:row;align-items:center;gap:12px;min-height:32px}}");
        css.Append(CultureInfo.InvariantCulture, $".{name} input{{appearance:none;width:40px;height:20px;flex:0 0 40px;margin:0;border:1px solid;border-radius:10px;background-size:18px 18px;background-repeat:no-repeat;background-position:0 0;transition:background-position .2s cubic-bezier(.33,1,.68,1);cursor:pointer}}");
        foreach (var (selector, state) in states)
        {
            css.Append(CultureInfo.InvariantCulture, $".{name} input{selector}{{{Track(state, false)}}}");
            css.Append(CultureInfo.InvariantCulture, $".{name} input:checked{selector}{{{Track(state, true)}}}");
        }

        css.Append(CultureInfo.InvariantCulture, $".{name}:has(input:focus-visible){{outline:2px solid;{FocusRings.Inside}}}");
        css.Append(CultureInfo.InvariantCulture, $".{name} input:checked~.off,.{name} input:not(:checked)~.on{{display:none}}\n");
        context.Sheet.AddRule(name, css.ToString());
        return name;
    }

    private static string BoxLook(HtmlContext context, CheckBox check)
    {
        string Paint(string part, string state) => ThemeResources.Paint(check, $"CheckBox{part}{state}") ?? "transparent";
        string Box(string state) =>
            $"border-color:{Paint("CheckBackgroundStroke", state)};background:{Paint("CheckBackgroundFill", state)};color:{Paint("CheckGlyphForeground", state)}";
        var states = check.IsEffectivelyEnabled ? new[] { (string.Empty, string.Empty), (":hover", "PointerOver"), (":active", "Pressed") } : [(string.Empty, "Disabled")];
        var name = "tr" + CssValues.Hash(string.Concat(states.Select(state => Box("Unchecked" + state.Item2) + Box("Checked" + state.Item2) + Box("Indeterminate" + state.Item2))));
        var css = new StringBuilder();
        foreach (var (selector, state) in states)
        {
            css.Append(CultureInfo.InvariantCulture, $".{name}>.u3{selector} .box{{{Box("Unchecked" + state)}}}");
            css.Append(CultureInfo.InvariantCulture, $".{name}>.c3{selector} .box{{{Box("Checked" + state)}}}");
            css.Append(CultureInfo.InvariantCulture, $".{name}>.i3{selector} .box{{{Box("Indeterminate" + state)}}}");
        }

        context.Sheet.AddRule(name, css.Append('\n').ToString());
        return name;
    }
}

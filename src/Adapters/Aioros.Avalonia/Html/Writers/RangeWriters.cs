using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

internal static class RangeWriters
{
    private const string Indeterminate = "@keyframes pbi{from{background-position:-70% 0}to{background-position:170% 0}}\n"
        + "@keyframes pbv{from{background-position:0 170%}to{background-position:0 -70%}}\n";

    public static void WriteSlider(HtmlContext context, Slider slider, ParentKind parent)
    {
        var style = context.Box(slider, parent);
        var vertical = slider.Orientation == Orientation.Vertical;
        var classes = SliderLooks.Class(context.Sheet, slider, vertical);
        style.Append(vertical && double.IsNaN(slider.Height) && context.MinHeight(slider) > 0 ? $"min-height:{CssValues.Px(context.MinHeight(slider))};" : string.Empty);
        context.Plan.Literal("<input type=\"range\" name=\"f");
        context.Field(slider, RangeGroups.Key(slider));
        context.Plan.Literal($"\" min=\"{CssValues.Num(slider.Minimum)}\" max=\"{CssValues.Num(slider.Maximum)}\" step=\"any\" value=\"");
        context.Plan.Value(slider, RangeBase.ValueProperty, ValueFormat.CssNumber);
        context.Plan.Literal("\"");
        context.Plan.Literal(ChangedFields.Dragged(slider, RangeBase.ValueProperty));
        context.Plan.Literal(KeySteps(slider));
        context.Invalid(slider);
        context.Root(slider, classes, style);
        if (BoundStyles.Slots(slider).Count == 0)
        {
            context.Plan.Literal(" style=\"--v:");
            context.Plan.Value(slider, RangeBase.ValueProperty, ValueFormat.CssNumber);
            context.Plan.Literal("\"");
        }

        context.Plan.Literal($"{RangeParts.Disabled(slider)}>");
    }

    /// <summary>
    /// The steps the arrow keys and the page keys take on a slider that does not snap to its ticks, when they are not
    /// Avalonia's defaults (1 and 10): its <c>SmallChange</c> and <c>LargeChange</c>, which the framework's script applies,
    /// as the range input's own step also sets how far a drag snaps (RANGES-174). A slider that snaps to its ticks carries
    /// its tick frequency and both changes, and keeps <c>step="any"</c>: a step would make the browser snap a value its
    /// binding sets off the ticks, which Avalonia leaves where it is, so the script snaps only what the visitor's keys and
    /// drags give it, as <c>Slider.MoveToNextTick</c> and <c>Slider.SnapToTick</c> do (RANGES-182).
    /// </summary>
    private static string KeySteps(Slider slider) =>
        slider.IsSnapToTickEnabled && slider.TickFrequency > 0
            ? $" data-aioros-tick=\"{CssValues.Num(slider.TickFrequency)}\" data-aioros-small=\"{CssValues.Num(slider.SmallChange)}\" data-aioros-large=\"{CssValues.Num(slider.LargeChange)}\""
            : (CssValues.Num(slider.SmallChange) == "1" && CssValues.Num(slider.LargeChange) == "10") || slider.SmallChange <= 0
                ? string.Empty
                : $" data-aioros-small=\"{CssValues.Num(slider.SmallChange)}\" data-aioros-large=\"{CssValues.Num(slider.LargeChange > 0 ? slider.LargeChange : slider.SmallChange)}\"";

    /// <summary>Whether a range control is an app's or a library's own (a knob), which no writer of Avalonia's ranges draws (RANGES-65).</summary>
    public static bool Drawn(RangeBase range) => range.GetType().Assembly != typeof(RangeBase).Assembly;

    /// <summary>
    /// An app's own range control as its template's parts with a transparent range input over them, posting its value as
    /// it changes, so the browser gives it the pointer and the keyboard a range input has; its own input overrides run on
    /// the desktop only, as the build reports (RANGES-65); its column box places the template's root as Avalonia arranges it
    /// in the control's whole box (RANGES-173).
    /// </summary>
    public static void WriteDrawnRange(HtmlContext context, RangeBase range, ParentKind parent)
    {
        var style = context.Box(range, parent);
        style.Append("position:relative;");
        context.Plan.Literal("<div");
        context.Root(range, "c", style);
        context.Plan.Literal(">");
        ThemeLooks.ExpandTemplates(range);
        foreach (var part in range.GetVisualChildren().OfType<Control>())
        {
            context.Write(part, ParentKind.Single);
        }

        context.Sheet.AddRule("rgo", ".rgo{position:absolute;inset:0;width:100%;height:100%;margin:0;opacity:0;cursor:pointer}\n");
        var step = range.SmallChange > 0 ? CssValues.Num(range.SmallChange) : "any";
        context.Plan.Literal("<input type=\"range\" name=\"f");
        context.Field(range);
        context.Plan.Literal($"\" min=\"{CssValues.Num(range.Minimum)}\" max=\"{CssValues.Num(range.Maximum)}\" step=\"{step}\" value=\"");
        context.Plan.Value(range, RangeBase.ValueProperty, ValueFormat.CssNumber);
        context.Plan.Literal("\"" + ChangedFields.Dragged(range, RangeBase.ValueProperty) + $" class=\"rgo\"{RangeParts.Disabled(range)}></div>");
    }

    public static void WriteProgress(HtmlContext context, ProgressBar bar, ParentKind parent)
    {
        ThemeLooks.ExpandTemplates(bar);
        if (!bar.IsIndeterminate && bar.Orientation == Orientation.Horizontal && ThemeLooks.StyledTemplate(bar, typeof(ProgressBar))
            && RangeParts.Part<Control>(bar, "PART_Indicator") is { } indicator)
        {
            WriteTemplatedProgress(context, bar, parent, indicator);
            return;
        }

        var style = context.Box(bar, parent);
        var progress = ProgressClass(context.Sheet, bar);
        if (!bar.ShowProgressText)
        {
            WriteProgressElement(context, bar, progress, style.Append(Inset(bar)));
            return;
        }

        var text = RangeParts.Part<LayoutTransformControl>(bar, "PART_LayoutTransformControl")?.Child as TextBlock;
        BoxStyles.Font(style, text?.FontSize ?? bar.FontSize, text?.FontWeight ?? bar.FontWeight, text?.Foreground ?? bar.Foreground);
        style.Append("display:grid;align-items:center;justify-items:center;");
        context.Sheet.AddRule("pbt", ".pbt>*{grid-area:1/1}.pbt>progress{align-self:stretch;justify-self:stretch;height:auto}\n");
        context.Plan.Literal("<div");
        context.Root(bar, "pbt", style, attributes: false);
        context.Plan.Literal(">");
        WriteProgressElement(context, bar, progress, null);
        context.Plan.Literal("<span>");
        if (bar.IsIndeterminate)
        {
            context.Plan.Text(ProgressText(bar).Apply(bar.Value));
        }
        else
        {
            RangeParts.Slot(context, bar, RangeBase.ValueProperty, ProgressText(bar));
        }

        context.Plan.Literal("</span></div>");
    }

    /// <summary>
    /// The bar's padding, the margin Fluent's template gives its indicator (<c>ProgressBar.xaml:52-56</c>), inside the track,
    /// whose indicator is as wide as its value's share of the room it leaves (<c>ProgressBar.UpdateIndicator</c>), as the
    /// <c>progress</c> element's value fills its content box; a bar with no height of its own is as tall as the padding and
    /// no less than its minimum height, as the template's root measures the indicator's margin. A bound padding is its
    /// inline slot (<see cref="BoundStyles.Slots"/>), the border box then no shorter than it.
    /// </summary>
    private static string Inset(ProgressBar bar)
    {
        if (bar.Padding == default || bar.Orientation != Orientation.Horizontal || LocalBindings.IsBound(bar, TemplatedControl.PaddingProperty))
        {
            return string.Empty;
        }

        var height = double.IsNaN(bar.Height) ? $"height:{CssValues.Px(Math.Max(bar.MinHeight, bar.Padding.Top + bar.Padding.Bottom))};" : string.Empty;
        return CssValues.Padding(bar.Padding) + height;
    }

    /// <summary>The <c>progress</c> element: the control's root when <paramref name="style"/> is given, else inside the root that also holds its text.</summary>
    private static void WriteProgressElement(HtmlContext context, ProgressBar bar, string progress, StringBuilder? style)
    {
        if (bar.IsIndeterminate)
        {
            context.Plan.Literal("<progress");
        }
        else
        {
            var minimum = bar.Minimum;
            if (LocalBindings.IsBound(bar, RangeBase.MaximumProperty) && !bar.ShowProgressText)
            {
                context.Plan.Literal("<progress max=\"");
                RangeParts.Slot(context, bar, RangeBase.MaximumProperty, Slots.FormatOf("offset", CssValues.Num(minimum)));
                context.Plan.Literal("\" value=\"");
                RangeParts.Slot(context, bar, RangeBase.ValueProperty, Slots.FormatOf("offset", CssValues.Num(minimum)));
            }
            else
            {
                context.Plan.Literal($"<progress max=\"{CssValues.Num(bar.Maximum - minimum)}\" value=\"");
                RangeParts.Slot(context, bar, RangeBase.ValueProperty, Slots.FormatOf("offset", CssValues.Num(minimum), bar.Maximum.ToString("R", CultureInfo.InvariantCulture)));
            }

            context.Plan.Literal("\"");
        }

        if (style is null)
        {
            context.Attributes(bar);
            context.Plan.Literal($" class=\"{progress}\"");
        }
        else
        {
            context.Root(bar, progress, style);
        }

        context.Plan.Literal("></progress>");
    }

    /// <summary>
    /// A progress bar whose template a style sets (a gradient fill over a track with tick marks) as its template's parts
    /// inside a <c>progressbar</c> column box that places the template's root as Avalonia arranges it in the bar's whole box
    /// (RANGES-172), its indicator as wide as its value's share of the bar, as Avalonia sizes <c>PART_Indicator</c>, from the
    /// value written in the box's style, so every value writes the same parts (RANGES-156).
    /// </summary>
    private static void WriteTemplatedProgress(HtmlContext context, ProgressBar bar, ParentKind parent, Control indicator)
    {
        var span = bar.Maximum - bar.Minimum;
        context.Sheet.AddRule("pbx", $".pbx{{max-width:100%}}\n");
        var fill = $"pbw{CssValues.Hash(CssValues.Num(bar.Minimum) + "|" + CssValues.Num(span))}";
        context.Sheet.AddRule(fill, $".{fill}{{width:clamp(0%,calc((var(--v) - {CssValues.Num(bar.Minimum)}) / {CssValues.Num(span > 0 ? span : 1)} * 100%),100%)!important}}\n");
        var style = context.Box(bar, parent);
        context.Plan.Literal($"<div role=\"progressbar\" aria-valuemin=\"{CssValues.Num(bar.Minimum)}\" aria-valuemax=\"{CssValues.Num(bar.Maximum)}\" aria-valuenow=\"");
        context.Plan.Value(bar, RangeBase.ValueProperty, ValueFormat.CssNumber);
        context.Plan.Literal("\"");
        context.Root(bar, "c pbx", style);
        if (BoundStyles.Slots(bar).Count == 0)
        {
            context.Plan.Literal(" style=\"--v:");
            context.Plan.Value(bar, RangeBase.ValueProperty, ValueFormat.CssNumber);
            context.Plan.Literal("\"");
        }

        context.Plan.Literal(">");
        context.PartClasses[indicator] = fill;
        var held = indicator.SetValue(Layoutable.WidthProperty, double.NaN, global::Avalonia.Data.BindingPriority.Animation);
        try
        {
            foreach (var part in bar.GetVisualChildren().OfType<Control>())
            {
                context.Write(part, ParentKind.Single);
            }
        }
        finally
        {
            held?.Dispose();
            context.PartClasses.Remove(indicator);
        }

        context.Plan.Literal("</div>");
    }

    private static Format ProgressText(ProgressBar bar) =>
        Slots.FormatOf("progress-text", null, bar.Minimum.ToString("R", CultureInfo.InvariantCulture), bar.Maximum.ToString("R", CultureInfo.InvariantCulture), bar.ProgressTextFormat ?? "{1:0}%");

    /// <summary>
    /// The class of a native progress bar's look, its size Fluent's <c>MinHeight</c> (and <c>MinWidth</c> when vertical)
    /// under <c>:where()</c>, so the bar's own box class, which holds a <c>Height</c> its style sets (Parcel's 8 px trip
    /// bar), wins whichever of the two rules the page's sheet holds first, as Avalonia's <c>Height</c> wins over
    /// <c>MinHeight</c>. A horizontal bar's width is <c>auto</c> with no intrinsic width of its own, so its <c>MinWidth</c>
    /// sizes it where its parent sizes it by its content and a slot that stretches it fills it less its margins
    /// (<see cref="IntrinsicWidths"/>, RANGES-183, LAYOUT-291).
    /// </summary>
    private static string ProgressClass(StyleSheet sheet, ProgressBar bar)
    {
        var vertical = bar.Orientation == Orientation.Vertical;
        var (track, value) = (RangeParts.Color(bar.Background), RangeParts.Color(bar.Foreground));
        var followed = BoundStyles.Progress(bar);
        var gradient = followed ? null : CssGradients.Of(bar.Foreground);
        value = followed ? "var(--pf)" : CssGradients.Parts(bar.Foreground) is { Stops: [var first, ..] } ? CssValues.Color(first.Color) : value;
        var fill = gradient ?? value;
        var radius = CssValues.Px(bar.CornerRadius.TopLeft);
        sheet.AddRule("pbi", Indeterminate);
        var css = new StringBuilder("{appearance:none;-webkit-appearance:none;display:block;border:0;overflow:hidden;");
        css.Append(vertical
            ? $"writing-mode:vertical-lr;direction:rtl;width:{CssValues.Px(bar.MinWidth)};height:100%;min-height:{CssValues.Px(bar.MinHeight)};"
            : $"width:auto;{IntrinsicWidths.Of(0)}height:{CssValues.Px(bar.MinHeight)};");
        css.Append(CultureInfo.InvariantCulture, $"border-radius:{radius};background:{track};color:{value}}}");
        css.Append(CultureInfo.InvariantCulture, $"$::-webkit-progress-bar{{background:transparent}}$::-webkit-progress-value{{background:{fill};border-radius:{radius}}}");
        css.Append(CultureInfo.InvariantCulture, $"$::-moz-progress-bar{{background:{fill};border-radius:{radius}}}");
        css.Append(CultureInfo.InvariantCulture, $"$:indeterminate{{background:{gradient ?? $"linear-gradient({value},{value})"} 0 0/{(vertical ? "100% 40%" : "40% 100%")} no-repeat,{track};");
        css.Append(CultureInfo.InvariantCulture, $"animation:{(vertical ? "pbv" : "pbi")} 2s cubic-bezier(.4,0,.6,1) infinite}}$:indeterminate::-moz-progress-bar{{background:transparent}}");
        var text = css.ToString();
        var name = "pb" + CssValues.Hash(text);
        sheet.AddRule(name, $":where(.{name}){text.Replace("$", "." + name, StringComparison.Ordinal)}\n");
        return name;
    }
}

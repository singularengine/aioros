using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// Where a single-line field places its line in a box taller than it, as Fluent's <c>TextBox</c> template places its
/// <c>TextPresenter</c> by the box's <c>VerticalContentAlignment</c> (<c>Stretch</c> and <c>Top</c> at the top,
/// <c>Bottom</c> at the bottom), where Chromium always centres an <c>&lt;input&gt;</c>'s line: a box Avalonia draws its
/// line elsewhere in is framed (TEXT-205), and the frame places the line where Avalonia does for any height; a number
/// box keeps its <c>&lt;input&gt;</c> and its spinner, and places its line in the input's own text field (TEXT-243).
/// </summary>
internal static class FieldPlacements
{
    /// <summary>
    /// How far, in pixels, a line centred as Chromium centres it may be from where Avalonia draws it and the box stay a
    /// plain <c>&lt;input&gt;</c>: Fluent's own 32 px box is 2 px taller than its line, its padding and its border.
    /// </summary>
    private const double MostOff = 1;

    /// <summary>What decides whether a box is taller than its line: bound to the model, another value could make it taller, so the box is framed whatever the compiled page's value (TEXT-241).</summary>
    private static readonly AvaloniaProperty[] Sizing =
        [Layoutable.HeightProperty, Layoutable.MinHeightProperty, Layoutable.MaxHeightProperty, TemplatedControl.PaddingProperty, TemplatedControl.BorderThicknessProperty, TextBox.LineHeightProperty, TemplatedControl.FontSizeProperty];

    /// <summary>
    /// Where a single-line field (<paramref name="field"/>, the owner's own or its template's text box) places its line,
    /// <c>Top</c> or <c>Bottom</c>, or nothing where Chromium's centred line is Avalonia's: by the height Avalonia lays the
    /// owner out at, which its height, its minimum or a parent that stretches it gives (TEXT-240); always when a size is
    /// bound (TEXT-241) or another state of the queries around it is framed; never when the content alignment is bound,
    /// which no class follows. A number box gives its own <paramref name="frame"/>, whose padding and border hold the line.
    /// </summary>
    public static VerticalAlignment? Placed(HtmlContext context, Control owner, TextBox field, Frame? frame = null)
    {
        var alignment = field.VerticalContentAlignment;
        if (alignment == VerticalAlignment.Center || LocalBindings.IsBound(field, TextBox.VerticalContentAlignmentProperty) || LocalBindings.IsBound(owner, NumericUpDown.VerticalContentAlignmentProperty)
            || (!double.IsNaN(field.LineHeight) && field.LineHeight > 0 ? field.LineHeight : LineSpacing.Line(field, field.FontSize)) is not { } text)
        {
            return null;
        }

        var placed = alignment == VerticalAlignment.Bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        if (Sizing.Any(property => LocalBindings.IsBound(owner, property))
            || (frame is null && context.Flags.Framed && context.Flags.Outputs.Elsewhere(owner, static written => written.StartsWith("<label", StringComparison.Ordinal))))
        {
            return placed;
        }

        var (padding, border) = frame is { } own ? (own.Padding, own.Thickness) : (field.Padding, field.BorderThickness);
        var line = text + padding.Top + padding.Bottom + border.Top + border.Bottom;
        return (frame is null ? Height(owner, field) : Height(owner)) > line + MostOff * 2 ? placed : null;
    }

    /// <summary>
    /// Whether the window holds a single-line field a parent may stretch taller than its line, not laid out yet: the page
    /// is laid out before it is written, so the field is framed by the height Avalonia arranges it at (TEXT-240). A field
    /// in a vertical stack or on a canvas is as tall as it measures, which its own values decide.
    /// </summary>
    public static bool Unmeasured(Window window) =>
        window.GetVisualDescendants().OfType<Control>().Any(static control => !control.IsArrangeValid && Candidate(control));

    private static bool Candidate(Control control) =>
        control is TextBox { AcceptsReturn: false, TemplatedParent: null, VerticalContentAlignment: not VerticalAlignment.Center } or AutoCompleteBox or NumericUpDown { VerticalContentAlignment: not VerticalAlignment.Center }
        && control.VerticalAlignment == VerticalAlignment.Stretch
        && control.GetVisualParent() is not (StackPanel { Orientation: Orientation.Vertical } or Canvas);

    /// <summary>
    /// The height the box may draw its line in: the larger of its own height or minimum and the height Avalonia lays it out
    /// at, its template's border part's, which leaves out the validation messages its template shows below it, or else the
    /// owner's; a frame is right at any height, so a box framed for its own height stays framed where a limit holds it lower.
    /// </summary>
    private static double Height(Control owner, TextBox field) =>
        Math.Max(Declared(owner), FieldLooks.Part<Border>(field, "PART_BorderElement") is { IsArrangeValid: true } part ? part.Bounds.Height : Laid(owner));

    private static double Height(Control owner) => Math.Max(Declared(owner), Laid(owner));

    private static double Laid(Control owner) => owner.IsArrangeValid ? owner.Bounds.Height : 0;

    private static double Declared(Control owner) => Math.Max(owner.MinHeight, double.IsNaN(owner.Height) ? 0 : owner.Height);
}

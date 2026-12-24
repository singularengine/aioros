using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Styling;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// Key frames between gradient brushes (MOTION-42). Avalonia's <c>GradientBrushAnimator</c> moves each stop's offset and
/// color, the shorter list repeating its last stop; CSS does not interpolate gradient images, so each stop's color and
/// position is a registered custom property (<c>@property</c>) the element's gradient reads and the key frames set.
/// Only a gradient the element paints itself moves: a text's foreground over its glyphs, a border's, a panel's or a
/// text's background, a box shape's fill; the key frames' gradients share one geometry and pad their ends.
/// </summary>
internal static class GradientMotion
{
    public sealed record Moved(StyledProperty<IBrush?> Property, string Key, int Count, string Open);

    /// <summary>The gradient the control's style animations move, the first one that moves one.</summary>
    public static Moved? Of(Control control, IEnumerable<Animation> animations)
    {
        foreach (var animation in animations)
        {
            foreach (var property in Painted(control))
            {
                if (For(control, animation, property) is { } moved)
                {
                    return moved;
                }
            }
        }

        return null;
    }

    /// <summary>The key frames' declarations of a moving gradient's stops, or null for a frame value of another gradient.</summary>
    public static string? Frame(Moved moved, Control control, IGradientBrush brush) =>
        CssGradients.Parts(brush, BoxStyles.Sized(control)) is { } parts && parts.Open == moved.Open ? Values(moved, parts.Stops) : null;

    /// <summary>
    /// The class of an element whose gradient moves: its rule paints the gradient from the registered stops, set at rest to
    /// the base brush's, over a text's glyphs for a foreground, more specific than the element's own class.
    /// </summary>
    public static string? Class(Control control, StyleSheet sheet, IEnumerable<Animation> animations)
    {
        if (Of(control, animations) is not { } moved)
        {
            return null;
        }

        var name = moved.Key + "r";
        var registered = new StringBuilder();
        for (var index = 0; index < moved.Count; index++)
        {
            registered.Append(CultureInfo.InvariantCulture, $"@property --{moved.Key}c{index}{{syntax:\"<color>\";inherits:false;initial-value:transparent}}\n@property --{moved.Key}p{index}{{syntax:\"<percentage>\";inherits:false;initial-value:0%}}\n");
        }

        var rest = control.GetBaseValue(moved.Property) is { HasValue: true, Value: IGradientBrush settled } && Frame(moved, control, settled) is { } own
            ? own
            : string.Empty;
        var stops = string.Join(',', Enumerable.Range(0, moved.Count).Select(index => $"var(--{moved.Key}c{index}) var(--{moved.Key}p{index})"));
        var text = moved.Property == TextElement.ForegroundProperty
            ? "background-clip:text;-webkit-background-clip:text;color:transparent;-webkit-text-fill-color:transparent;"
            : string.Empty;
        sheet.AddRule(name, $"{registered}.{name}.{name}{{{rest}background:{moved.Open}{stops});{text}}}\n");
        return name;
    }

    private static Moved? For(Control control, Animation animation, StyledProperty<IBrush?> property)
    {
        var brushes = animation.Children.SelectMany(frame => frame.Setters.OfType<Setter>())
            .Where(setter => setter.Property == property).Select(setter => setter.Value).ToList();
        if (brushes.Count == 0 || brushes.Any(value => value is not IGradientBrush { SpreadMethod: GradientSpreadMethod.Pad }))
        {
            return null;
        }

        var parts = brushes.Cast<IGradientBrush>().Select(brush => CssGradients.Parts(brush, BoxStyles.Sized(control))).ToList();
        if (parts.Any(part => part is null) || parts.Select(part => part!.Value.Open).Distinct(StringComparer.Ordinal).Count() != 1)
        {
            return null;
        }

        var key = "g" + CssValues.Hash(property.Name + string.Join('|', parts.Select(part => part!.Value.Open + string.Join(',', part.Value.Stops))));
        var count = parts.Max(part => part!.Value.Stops.Count);
        if (control.GetBaseValue(property) is { HasValue: true, Value: IGradientBrush settled } && CssGradients.Parts(settled, BoxStyles.Sized(control)) is { } own && own.Open == parts[0]!.Value.Open)
        {
            count = Math.Max(count, own.Stops.Count);
        }

        return new Moved(property, key, count, parts[0]!.Value.Open);
    }

    private static string Values(Moved moved, List<(Color Color, double Percent)> stops)
    {
        var values = new StringBuilder();
        for (var index = 0; index < moved.Count; index++)
        {
            var (color, percent) = stops[Math.Min(index, stops.Count - 1)];
            values.Append(CultureInfo.InvariantCulture, $"--{moved.Key}c{index}:{CssValues.Color(color)};--{moved.Key}p{index}:{CssValues.Num(percent)}%;");
        }

        return values.ToString();
    }

    private static IEnumerable<StyledProperty<IBrush?>> Painted(Control control) => control switch
    {
        TextBlock => [TextElement.ForegroundProperty, TextBlock.BackgroundProperty],
        Border => [Border.BackgroundProperty],
        Panel => [Panel.BackgroundProperty],
        Shape shape when Writers.ShapeWriters.FillsBox(shape) => [Shape.FillProperty],
        _ => [],
    };
}

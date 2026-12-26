using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace Aioros.Avalonia.Plans;

/// <summary>Bindings a plan cannot reproduce yet; a page that has one is not planned rather than planned wrong.</summary>
internal static class BindingLimits
{
    public static string? Unreproducible(Control control)
    {
        foreach (var property in AvaloniaPropertyRegistry.Instance.GetRegistered(control).Concat(AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(control.GetType())))
        {
            if (BindingOperations.GetBindingExpressionBase(control, property) is not { } expression || BindingSources.IsConstant(expression, control))
            {
                continue;
            }

            if (expression.GetType().Name.Contains("MultiBinding", StringComparison.Ordinal) && !Converts(control, property))
            {
                return $"{control.GetType().Name}.{property.Name} is bound with a MultiBinding";
            }

            if (BindingFormats.Converter(expression) is { } converter && (!(BoundConverters.Plain(property.PropertyType) || property == Visual.RenderTransformProperty || property == LayoutTransformControl.LayoutTransformProperty) || BoundConverters.Spec(expression, string.Empty, property.PropertyType) is null) && !Converts(control, property) && !Html.Variants.LearnedValues.Learns(control, property))
            {
                return $"{control.GetType().Name}.{property.Name} is bound through a converter ({converter.GetType().Name})";
            }
        }

        return null;
    }

    private static bool Converts(Control control, AvaloniaProperty property) =>
        property == Visual.IsVisibleProperty || property == Visual.ClipProperty || property == TextBlock.TextProperty || property == ToolTip.TipProperty || property == global::Avalonia.Automation.AutomationProperties.NameProperty || property.Name.StartsWith("__AvaloniaReserved::Classes::", StringComparison.Ordinal)
        || Paints(control, property) || (property == global::Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty && control is RadioButton)
        || Drawn(property) || (control is TextBlock && Texts(property));

    /// <summary>A box's background, an image's source, a shape's paints and a progress bar's color, which the plan's slots convert and write for any value.</summary>
    private static bool Paints(Control control, AvaloniaProperty property) =>
        (property == Border.BackgroundProperty && control is Border) || (property == Panel.BackgroundProperty && control is Panel) || (property == Image.SourceProperty && control is Image)
        || ((property == global::Avalonia.Controls.Shapes.Shape.FillProperty || property == global::Avalonia.Controls.Shapes.Shape.StrokeProperty) && control is global::Avalonia.Controls.Shapes.Shape)
        || Progress(control, property);

    /// <summary>A text's foreground, and its inlines, which the plan's slot converts and writes for any value (TEXT-200).</summary>
    private static bool Texts(AvaloniaProperty property) =>
        property == global::Avalonia.Controls.Documents.TextElement.ForegroundProperty || property == TextBlock.InlinesProperty;

    /// <summary>A progress bar's color, which the plan's <c>--pf</c> slot converts and writes for any brush (RANGES-171), as it writes a bound one (RANGES-170).</summary>
    private static bool Progress(Control control, AvaloniaProperty property) =>
        property == global::Avalonia.Controls.Documents.TextElement.ForegroundProperty && Html.Looks.BoundStyles.Progress(control);

    /// <summary>A shape's points, which the plan's slot converts and draws for any value (MEDIA-258), as it draws bound points.</summary>
    private static bool Drawn(AvaloniaProperty property) =>
        property == global::Avalonia.Controls.Shapes.Polyline.PointsProperty || property == global::Avalonia.Controls.Shapes.Polygon.PointsProperty;
}

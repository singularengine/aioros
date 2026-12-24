using Avalonia;
using Avalonia.Data;

namespace Aioros.Avalonia.Plans;

/// <summary>A property's binding a style's setter gives it (<c>&lt;Setter Property="Canvas.Left" Value="{Binding X}"/&gt;</c>), active or not.</summary>
internal static class StyleBindings
{
    public static BindingExpressionBase? Of(AvaloniaObject target, AvaloniaProperty property) =>
        BindingOperations.GetBindingExpressionBase(target, property) is { } expression
        && expression.GetType().Name is "BindingExpression" or "TypedBindingExpression`2"
        && BindingFormats.Priority(expression) is BindingPriority.Style or BindingPriority.StyleTrigger
            ? expression
            : null;
}

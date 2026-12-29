using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Data;
using Avalonia.Diagnostics;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// Whether an element's value of an inherited property (a text color, a font) is its own or its parent's, the one source
/// question the web needs for such a property: CSS inherits a value down the elements as Avalonia does down the visual
/// tree (<c>ValueStore.GetDiagnostic</c> gives an element its own value, else an ancestor's, else the default), so an
/// element is written its value where it has one of its own, whatever gives it (its own, a style, its template, an
/// animation), and left to inherit elsewhere, where its value is its parent's and follows the parent's states.
/// </summary>
internal static class InheritedValues
{
    /// <summary>Whether the element has a value of its own for the inherited property, from any source, rather than its parent's.</summary>
    public static bool Own(AvaloniaObject element, AvaloniaProperty property) => element.IsSet(property);

    /// <summary>Whether the element's value of the inherited property is an ancestor's, rather than its own or the default.</summary>
    public static bool FromAncestor(AvaloniaObject element, AvaloniaProperty property) => element.GetDiagnostic(property).Priority == BindingPriority.Inherited;

    /// <summary>
    /// Whether an element's value of the inherited property is the one an ancestor gives it: no element from it up to the
    /// ancestor has a value of its own, but for a template part that forwards its templated control's
    /// (<c>{TemplateBinding Foreground}</c>), which then still inherits.
    /// </summary>
    public static bool Reaches(Visual element, Visual ancestor, AvaloniaProperty property)
    {
        for (var current = element; current is not null; current = current.GetVisualParent())
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }

            if (Own(current, property) && !Forwards(current, property))
            {
                return false;
            }
        }

        return false;
    }

    private static bool Forwards(Visual part, AvaloniaProperty property) =>
        part.TemplatedParent is StyledElement parent && BindingOperations.GetBindingExpressionBase(part, property) is { } expression
        && TemplateBindings.Property(expression, parent) == property;
}

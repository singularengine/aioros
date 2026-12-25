using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Data;
using Avalonia.Diagnostics;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// A text size or line height a panel binds for the texts it holds (<c>&lt;Grid TextElement.FontSize="{Binding Size}"
/// TextBlock.LineHeight="{Binding Line}"&gt;</c>, a reader's text size): the panel writes the bound value in its inline style
/// as a custom property (<see cref="Name"/>), which CSS inherits through every element between, and each text that
/// inherits it from there reads it (<c>font-size:var(--aioros-font-size)</c>), so the plan writes each model's value.
/// </summary>
internal static class InheritedText
{
    /// <summary>The custom property a panel's bound value of an inherited text property is written to.</summary>
    public static string Name(AvaloniaProperty property) => property == TextBlock.LineHeightProperty ? "--aioros-line-height" : "--aioros-font-size";

    /// <summary>Whether the control holds texts that inherit the property it binds, rather than showing it as a text itself.</summary>
    public static bool Holds(Control control, AvaloniaProperty property) =>
        control is not TextBlock && (property == TextElement.FontSizeProperty || property == TextBlock.LineHeightProperty) && LocalBindings.IsBound(control, property);

    /// <summary>Whether the control's value of the property is inherited from an ancestor that binds it.</summary>
    public static bool FromBound(Control control, AvaloniaProperty property)
    {
        AvaloniaObject? element = control;
        while (element is not null && element.GetDiagnostic(property).Priority == BindingPriority.Inherited)
        {
            element = (element as Visual)?.GetVisualParent() ?? (element as ILogical)?.GetLogicalParent() as AvaloniaObject;
        }

        return element is not null && !ReferenceEquals(element, control) && LocalBindings.IsBound(element, property);
    }

    /// <summary>The declaration of a text whose value of the property it inherits from a binding: the custom property, or nothing.</summary>
    public static string? Read(Control control, AvaloniaProperty property, string css) =>
        FromBound(control, property) ? $"{css}:var({Name(property)});" : null;
}

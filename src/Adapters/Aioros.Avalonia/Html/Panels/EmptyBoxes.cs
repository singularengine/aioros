using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// A box that draws nothing of its own, and so lets the pointer through to what is under it while its children take it:
/// a panel, a content presenter or a templated control without a background, a border without a background, a border brush
/// or a shadow, and any other control written as a plain box, as Avalonia's hit test reaches only a visual that drew
/// something where the pointer is (its draw list, so a panel with a null background is passed through and one with a
/// transparent background is hit). A scroll viewer keeps the pointer for the wheel, and a link, a drop target (<c>DragDrop.AllowDrop</c>),
/// a drag source or target and a range's track keep theirs, as a web link or drop zone takes the pointer on its whole box. The same rule lets a drawing's <c>&lt;svg&gt;</c> box through to its
/// painted shapes.
/// </summary>
internal static class EmptyBoxes
{
    private const string Through = "eb";

    /// <summary>The class whose rule passes the pointer through the element and gives it back to its children.</summary>
    public static string Class(StyleSheet sheet)
    {
        sheet.AddRule(Through, $".{Through}>*{{pointer-events:auto}}.{Through}{{pointer-events:none}}\n");
        return Through;
    }

    /// <summary>The class of a control written as a plain box when it draws nothing, or nothing.</summary>
    public static string? Of(Control control, StyleSheet sheet) =>
        DrawsNothing(control) && !global::Avalonia.Input.DragDrop.GetAllowDrop(control) && !Writers.DragWriters.Marks(control) && !Writers.RangeGroups.Marks(control) && !LinkAddresses.Links(control) ? Class(sheet) : null;

    private static bool DrawsNothing(Control control) => control switch
    {
        ScrollViewer => false,
        Panel panel => Unpainted(panel, Panel.BackgroundProperty),
        Border border => Unpainted(border, Border.BackgroundProperty) && Unpainted(border, Border.BorderBrushProperty) && border.BoxShadow.Count == 0 && !LocalBindings.IsBound(border, Border.BoxShadowProperty),
        ContentPresenter presenter => Unpainted(presenter, ContentPresenter.BackgroundProperty) && Unpainted(presenter, ContentPresenter.BorderBrushProperty),
        TemplatedControl templated => Unpainted(templated, TemplatedControl.BackgroundProperty) && Unpainted(templated, TemplatedControl.BorderBrushProperty),
        _ => true,
    };

    private static bool Unpainted(Control control, AvaloniaProperty property) => control.GetValue(property) is null && !LocalBindings.IsBound(control, property);
}

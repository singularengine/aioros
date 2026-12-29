using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Diagnostics;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>The controls the web clips because their type clips to its bounds by default (LAYOUT-248).</summary>
internal static class TypeClips
{
    /// <summary>
    /// Whether a control clips to its bounds because its type does by default, a value no style or template set: Avalonia's
    /// <c>TemplatedControl</c>, <c>LayoutTransformControl</c> and <c>TextBlock</c> override <c>ClipToBounds</c>'s default to
    /// true in their static constructors (as <c>RelativePanel</c> and <c>Viewbox</c> do, which their writers clip), so a
    /// child's shadow or a content larger than the control is cut at its edge (LAYOUT-248). A content host (a
    /// <c>ContentControl</c>, a <c>UserControl</c>, a <c>TransitioningContentControl</c>) is clipped where it has a size or
    /// a maximum of its own, the only way its content outgrows it, so a page's root and the views sized by their content
    /// keep their elements; the other templated controls are written as the web's own elements or by writers that clip
    /// their content (BUTTONS-344), and an <c>overflow</c> on them would cut the focus rings their parts draw past their
    /// box, which Avalonia draws in its adorner layer, unclipped. A text is clipped down only where its own height or
    /// maximum can make it shorter than its lines, and across by its writer. CSS's
    /// <c>overflow:clip</c> clips without making a scroll container, so the box lays out as before.
    /// </summary>
    public static bool Applies(Control control) =>
        control.ClipToBounds
        && control.GetDiagnostic(Visual.ClipToBoundsProperty).Priority is BindingPriority.Unset
        && (control is LayoutTransformControl || ((Hosts(control) || control is TextBlock) && OwnSize(control)));

    private static bool Hosts(Control control) => control is UserControl or TransitioningContentControl || control.GetType() == typeof(ContentControl);

    /// <summary>Whether a control has a size or a maximum of its own on either axis, the only way its content can be larger than it but for a shadow.</summary>
    private static bool OwnSize(Control control) =>
        !double.IsNaN(control.Height) || double.IsFinite(control.MaxHeight) || (control is not TextBlock && (!double.IsNaN(control.Width) || double.IsFinite(control.MaxWidth)));
}

using Avalonia;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// The width a native element takes where its parent sizes it by its content, when the browser's own would differ from
/// what Avalonia measures: a range input is 129 px, a progress element <c>10em</c>, a date input its locale's field and
/// a table of a percentage width a million pixels wide there, where Avalonia's slider desires its thumb
/// (<c>Track.MeasureOverride</c>, <c>src/Avalonia.Controls/Primitives/Track.cs:188-210</c>), its progress bar its
/// <c>MinWidth</c> (Fluent's <c>ProgressBar.xaml:104-107</c>), its date picker its text box and button, and its data grid
/// its columns. Size containment on the inline axis gives the element the width Avalonia measures as its intrinsic one
/// (CSS Containment 2 §3.2, CSS Box Sizing 4 <c>contain-intrinsic-inline-size</c>), so an element whose width is
/// <c>auto</c> is that wide in a row, a wrap line, a canvas, an automatic track or a parent sized by its content, and
/// still fills a slot that stretches it (LAYOUT-291).
/// </summary>
internal static class IntrinsicWidths
{
    /// <summary>The declarations that make <paramref name="width"/> the element's intrinsic inline size.</summary>
    public static string Of(double width) => $"contain:inline-size;contain-intrinsic-inline-size:{CssValues.Px(Math.Max(0, width))};";

    /// <summary>The control's border-box width as Avalonia measures it with unbounded room, its margins left out.</summary>
    public static double Unbounded(Control control)
    {
        control.Measure(Size.Infinity);
        return control.DesiredSize.Width - control.Margin.Left - control.Margin.Right;
    }
}

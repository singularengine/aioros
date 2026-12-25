using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// An element's adorner (<c>AdornerLayer.Adorner</c>: a room's dimension tags over a floor plan), which Avalonia lays over
/// its element in the window's adorner layer, arranged to the element's bounds: written right after the element as a box
/// positioned on it with CSS anchor positioning (the element's <c>anchor-name</c>, the adorner's <c>position-anchor</c>,
/// its sides at the anchor's and its size the anchor's), so it covers the element wherever the layout puts it and draws
/// above it, its content laid out in it as Avalonia lays it out in the element's box. An adorned element is named by how
/// many adorned elements hold it, so every item of a list is named alike, and each adorner, written right after its
/// element, takes the last element of its name before it in the document, as CSS resolves an anchor: its own, as an
/// adorned element inside it has another name.
/// </summary>
internal static class Adorners
{
    public static Control? Of(Control control) => AdornerLayer.GetAdorner(control) as Control;

    /// <summary>The anchor name of the adorned element, by the number of adorned elements that hold it.</summary>
    public static string Anchor(Control control) =>
        "--aioros-adorned" + control.GetVisualAncestors().OfType<Control>().Count(static ancestor => Of(ancestor) is not null).ToString(CultureInfo.InvariantCulture);

    public static string Box(string anchor) =>
        $"position:absolute;position-anchor:{anchor};top:anchor(top);left:anchor(left);width:anchor-size(width);height:anchor-size(height);display:grid;grid-template:minmax(0,1fr)/minmax(0,1fr);z-index:1;";
}

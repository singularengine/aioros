using System.Globalization;
using System.Collections.Immutable;
using System.Text;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

internal static class PanelSurfaces
{
    /// <summary>The surface of a border, a framed presenter or a panel; the class of the ring a rounded gradient border around no fill is drawn by, or null.</summary>
    public static string? Surface(Control control, StringBuilder style, StyleSheet sheet)
    {
        if (control is Border border)
        {
            return Bordered(border, style, sheet);
        }

        if (control is ContentPresenter presenter && (Framed(presenter) || Aligns(presenter)))
        {
            Presented(presenter, style);
            return Aligns(presenter) && !Writers.MeasureRoom.Unbounded(presenter, horizontal: true) ? Held(sheet) : null;
        }
        else if (control is Decorator { Padding: var padding } && padding != default && !BoundStyles.Padding(control))
        {
            style.Append("padding:").Append(BoxStyles.Edges(BoxFloors.Squeezed(control, default, padding).Padding)).Append(';');
        }
        else if (control is Panel panel && !BoundStyles.Inlined(panel, Panel.BackgroundProperty) && CssValues.Paint(panel.Background, BoxStyles.Sized(panel)) is { } background)
        {
            style.Append("background:").Append(background).Append(';');
        }

        return null;
    }

    private static string? Bordered(Border border, StringBuilder style, StyleSheet sheet)
    {
        var radius = BoundStyles.Radius(border) ? default : border.CornerRadius;
        var padding = BoundStyles.Padding(border) ? default : border.Padding;
        var background = BoundStyles.Inlined(border, Border.BackgroundProperty) ? null : border.Background;
        var size = BoxStyles.Sized(border);
        var (thickness, inside) = BoxFloors.Squeezed(border, border.BorderThickness, padding);
        BoxStyles.Fill(style, background, border.BorderBrush, thickness, radius, inside, resetBorder: thickness != border.BorderThickness, size: size, ringed: true);
        style.Append(border.BoxShadow.Count > 0 && !BoundStyles.Shadow(border) ? "box-shadow:" + BoxStyles.Shadow(border.BoxShadow) + ";" : string.Empty);
        if (BoxStyles.RingGradient(background, border.BorderBrush, thickness, radius, size) is not { } gradient)
        {
            return null;
        }

        style.Append(style.ToString().Contains("position:", StringComparison.Ordinal) ? string.Empty : "position:relative;");
        var name = "rg" + CssValues.Hash(gradient + BoxStyles.Edges(thickness));
        sheet.AddRule(name, BoxStyles.Ring(name, gradient, thickness));
        return name;
    }

    public static void LayoutUniform(UniformGrid uniform, StringBuilder style)
    {
        style.Append(CultureInfo.InvariantCulture, $"display:grid;{SelfAlignment.Floor(uniform)}");
        style.Append(uniform.Rows == 1 && uniform.Columns == 0
            ? "grid-auto-flow:column;grid-auto-columns:minmax(0,1fr);"
            : $"grid-template-columns:repeat({Math.Max(1, uniform.Columns)},minmax(0,1fr));");
        style.Append(uniform.Rows > 0 ? $"grid-template-rows:repeat({uniform.Rows},minmax(0,1fr));" : "grid-auto-rows:minmax(0,1fr);");
        style.Append(CultureInfo.InvariantCulture, $"column-gap:{CssValues.Px(uniform.ColumnSpacing)};row-gap:{CssValues.Px(uniform.RowSpacing)};");
    }
    public static bool IsWrapper(Control control)
    {
        if (control is Panel or ScrollViewer || control is not (ContentPresenter or ItemsPresenter or TemplatedControl or Decorator))
        {
            return false;
        }

        if (control is ContentPresenter presenter)
        {
            return !Framed(presenter) && !Aligns(presenter);
        }

        if (control is Decorator { Padding: var padding } and not Border && (padding != default || BoundStyles.Padding(control)))
        {
            return false;
        }

        return control is not Border border || (CssValues.Paint(border.Background) is null && border.BorderThickness == default
            && border.Padding == default && border.CornerRadius == default && border.BoxShadow.Count == 0
            && !BoundStyles.Bound(border, Border.BackgroundProperty));
    }

    private static void Presented(ContentPresenter presenter, StringBuilder style)
    {
        var (thickness, inside) = BoxFloors.Squeezed(presenter, presenter.BorderThickness, presenter.Padding);
        BoxStyles.Fill(style, BoundStyles.Inlined(presenter, ContentPresenter.BackgroundProperty) ? null : presenter.Background, presenter.BorderBrush, thickness, presenter.CornerRadius, inside, resetBorder: thickness != presenter.BorderThickness, size: BoxStyles.Sized(presenter));
        style.Append(presenter.BoxShadow.Count > 0 ? "box-shadow:" + BoxStyles.Shadow(presenter.BoxShadow) + ";" : string.Empty);
        style.Append(!Aligns(presenter) ? string.Empty : presenter.HorizontalContentAlignment == HorizontalAlignment.Center ? "align-items:safe center;" : "align-items:safe flex-end;");
    }

    /// <summary>
    /// Whether a template's content presenter places its text away from its start: <c>ContentPresenter.ArrangeOverride</c>
    /// arranges its child at its desired width where its <c>HorizontalContentAlignment</c> is not <c>Stretch</c>, centered or
    /// at the end of its slot, its lines by the text's own <c>TextAlignment</c> inside it (a headered content control's presenters, bound to the control's, HeaderedContentControl.xaml:16-27).
    /// </summary>
    private static bool Aligns(ContentPresenter presenter) =>
        presenter is { Child: TextBlock, HorizontalContentAlignment: HorizontalAlignment.Center or HorizontalAlignment.Right };

    /// <summary>The class that holds an aligned presenter's text to its width, as <c>Layoutable.MeasureCore</c> clamps the text's desired size to the room it is given.</summary>
    private static string Held(StyleSheet sheet)
    {
        sheet.AddRule("pal", ":where(.pal)>*{max-width:100%}\n");
        return "pal";
    }

    /// <summary>
    /// Whether a template's content presenter draws a box of its own, as a <c>Border</c> does: a fill, a border, a
    /// shadow or padding (a library control's <c>Padding</c> its template gives the presenter), which the web writes.
    /// </summary>
    private static bool Framed(ContentPresenter presenter) =>
        CssValues.Paint(presenter.Background) is not null || presenter.BorderThickness != default || presenter.Padding != default || presenter.BoxShadow.Count > 0;
}

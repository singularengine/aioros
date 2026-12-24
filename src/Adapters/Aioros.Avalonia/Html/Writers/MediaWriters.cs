using System.Globalization;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Aioros.Avalonia.Html.Writers;

internal static class MediaWriters
{
    public static void WriteImage(HtmlContext context, Image image, ParentKind parent)
    {
        if (AsyncImageLoader.ImageLoader.GetSource(image) is not null || LocalBindings.IsBound(image, AsyncImageLoader.ImageLoader.SourceProperty))
        {
            WriteRemoteImage(context, image, parent);
            return;
        }

        if (image.Source is not Bitmap)
        {
            if (context.Plan.Planning && LocalBindings.IsBound(image, Image.SourceProperty))
            {
                context.Plan.Fail("Image.Source is bound to a value that is not a bitmap");
            }

            return;
        }

        var style = context.Box(image, parent);
        style.Append((double.IsNaN(image.Width), double.IsNaN(image.Height)) switch
        {
            (false, true) => "height:auto;",
            (true, false) => "width:auto;",
            (true, true) when Covers(image, parent) => "width:100%;height:100%;",
            (true, true) => "max-width:100%;height:auto;",
            _ => string.Empty,
        });
        style.Append(Fit(image.Stretch));
        context.Plan.Literal("<img src=\"");
        context.Plan.Value(image, Image.SourceProperty, ValueFormat.ImageSource);
        context.Plan.Literal($"\" alt=\"{CssValues.Encode(AutomationProperties.GetName(image))}\" width=\"");
        context.Plan.Value(image, Image.SourceProperty, ValueFormat.ImageWidth);
        context.Plan.Literal("\" height=\"");
        context.Plan.Value(image, Image.SourceProperty, ValueFormat.ImageHeight);
        context.Plan.Literal("\"");
        context.Root(image, null, style, attributes: false);
        context.Plan.Literal(">");
    }

    /// <summary>The source an image's bitmap is shown from (<see cref="ServedImages.Source"/>), empty for no bitmap.</summary>
    public static string Source(object? value) => value is Bitmap bitmap ? ServedImages.Source(bitmap) : string.Empty;

    /// <summary>The width of an image's bitmap in device-independent pixels, the <c>width</c> of its <c>&lt;img&gt;</c>.</summary>
    public static string Width(object? value) => value is Bitmap bitmap ? CssValues.Num(bitmap.Size.Width) : "0";

    /// <summary>The height of an image's bitmap in device-independent pixels, the <c>height</c> of its <c>&lt;img&gt;</c>.</summary>
    public static string Height(object? value) => value is Bitmap bitmap ? CssValues.Num(bitmap.Size.Height) : "0";

    private static void WriteRemoteImage(HtmlContext context, Image image, ParentKind parent)
    {
        var style = context.Box(image, parent);
        if (double.IsNaN(image.Width))
        {
            style.Append("width:100%;");
        }

        if (double.IsNaN(image.Height))
        {
            style.Append("height:auto;");
        }

        style.Append(Fit(image.Stretch));
        context.Plan.Literal("<img src=\"");
        context.Plan.Value(image, AsyncImageLoader.ImageLoader.SourceProperty);
        context.Plan.Literal("\" alt=\"");
        context.Plan.Value(image, AutomationProperties.NameProperty);
        context.Plan.Literal("\" loading=\"lazy\" decoding=\"async\"");
        context.Root(image, null, style, attributes: false);
        context.Plan.Literal(">");
    }

    /// <summary>
    /// Whether Avalonia arranges the image over its whole box: stretched both ways to fill it (<c>Fill</c> or
    /// <c>UniformToFill</c>) outside a stack, which would measure it with no room along its direction.
    /// </summary>
    private static bool Covers(Image image, ParentKind parent) =>
        image.Stretch is Stretch.Fill or Stretch.UniformToFill
        && parent is not (ParentKind.Column or ParentKind.Row or ParentKind.Wrap)
        && image.HorizontalAlignment == global::Avalonia.Layout.HorizontalAlignment.Stretch
        && image.VerticalAlignment == global::Avalonia.Layout.VerticalAlignment.Stretch;

    private static string Fit(Stretch stretch) => stretch switch
    {
        Stretch.None => "object-fit:none;",
        Stretch.Fill => "object-fit:fill;",
        Stretch.UniformToFill => "object-fit:cover;",
        _ => "object-fit:contain;",
    };

    public static void WriteViewbox(HtmlContext context, Viewbox viewbox, ParentKind parent)
    {
        if (viewbox.Child is not { } child)
        {
            return;
        }

        if (Varies(child))
        {
            WriteFitted(context, viewbox, child, parent);
            return;
        }

        child.Measure(Size.Infinity);
        var size = child.DesiredSize;
        var style = context.Box(viewbox, parent, size: viewbox.Stretch != Stretch.None);
        style.Append(viewbox.Stretch == Stretch.None ? string.Create(CultureInfo.InvariantCulture, $"width:{CssValues.Px(size.Width)};height:{CssValues.Px(size.Height)};") : string.Empty);
        style.Append(double.IsNaN(viewbox.Width) && double.IsNaN(viewbox.Height) && viewbox.Stretch != Stretch.None ? "width:100%;" : string.Empty);
        style.Append(viewbox.StretchDirection switch
        {
            StretchDirection.DownOnly => string.Create(CultureInfo.InvariantCulture, $"max-width:{CssValues.Px(size.Width)};max-height:{CssValues.Px(size.Height)};"),
            StretchDirection.UpOnly => string.Create(CultureInfo.InvariantCulture, $"min-width:{CssValues.Px(size.Width)};min-height:{CssValues.Px(size.Height)};"),
            _ => string.Empty,
        });
        var preserve = viewbox.Stretch switch
        {
            Stretch.Fill => "none",
            Stretch.UniformToFill => "xMidYMid slice",
            _ => "xMidYMid meet",
        };
        var width = CssValues.Num(size.Width);
        var height = CssValues.Num(size.Height);
        context.Plan.Literal($"<svg viewBox=\"0 0 {width} {height}\" preserveAspectRatio=\"{preserve}\" class=\"{context.Classes(viewbox, null, style)}\"><foreignObject width=\"{width}\" height=\"{height}\">");
        context.Plan.Begin(context.Plan.Scope);
        context.Write(child, ParentKind.Single);
        var written = context.Plan.End();
        if (context.Plan.Planning && !written.All(Unsized))
        {
            context.Plan.Fail("a Viewbox scales its child by the size Avalonia measures for it, and its child shows values of the model, whose size the plan cannot measure");
        }

        foreach (var node in written)
        {
            context.Plan.Add(node);
        }

        context.Plan.Literal("</foreignObject></svg>");
    }

    /// <summary>
    /// A viewbox whose child shows the model's values, so its size changes with each model: the child at its own size in a
    /// box the fit module scales it in (<c>data-aioros-fit</c>: the stretch, the stretch direction, the axes the box is
    /// given, and the alignment over the room left), as Avalonia scales it into the room it arranges.
    /// </summary>
    private static void WriteFitted(HtmlContext context, Viewbox viewbox, Control child, ParentKind parent)
    {
        var stretched = viewbox.Stretch != Stretch.None;
        var style = context.Box(viewbox, parent);
        var spread = double.IsNaN(viewbox.Width) && double.IsNaN(viewbox.Height) && stretched;
        style.Append(spread ? "width:100%;" : string.Empty).Append("position:relative;");
        var axes = (spread || !double.IsNaN(viewbox.Width) ? "w" : string.Empty) + (!double.IsNaN(viewbox.Height) ? "h" : string.Empty);
        style.Append(Centered(viewbox, parent, axes));
        var fit = string.Join(' ',
            viewbox.Stretch switch { Stretch.None => "n", Stretch.Fill => "f", Stretch.UniformToFill => "c", _ => "u" },
            viewbox.StretchDirection switch { StretchDirection.UpOnly => "u", StretchDirection.DownOnly => "d", _ => "b" },
            axes.Length == 0 ? "-" : axes,
            viewbox.HorizontalAlignment switch { HorizontalAlignment.Left => "0", HorizontalAlignment.Right => "1", _ => "0.5" },
            viewbox.VerticalAlignment switch { VerticalAlignment.Top => "0", VerticalAlignment.Bottom => "1", _ => "0.5" });
        context.Sheet.AddRule(FittedChild, $".{FittedChild}{{position:absolute;left:0;top:0;width:max-content;transform-origin:0 0}}\n");
        context.Plan.Literal($"<div class=\"{context.Classes(viewbox, null, style)}\" data-aioros-fit=\"{fit}\"><div class=\"{FittedChild}\">");
        context.Write(child, ParentKind.Single);
        context.Plan.Literal("</div></div>");
    }

    private const string FittedChild = "vbf";

    /// <summary>
    /// The place of a fitted viewbox stretched along an axis it takes the scaled child's length on: Avalonia arranges a
    /// control smaller than its slot at the slot's center where it is stretched.
    /// </summary>
    private static string Centered(Viewbox viewbox, ParentKind parent, string axes)
    {
        var across = viewbox.HorizontalAlignment == HorizontalAlignment.Stretch && !axes.Contains('w', StringComparison.Ordinal);
        var down = viewbox.VerticalAlignment == VerticalAlignment.Stretch && !axes.Contains('h', StringComparison.Ordinal);
        return parent switch
        {
            ParentKind.Column or ParentKind.Single => across ? "align-self:center;" : string.Empty,
            ParentKind.Grid or ParentKind.Overlay or ParentKind.Dock or ParentKind.Uniform => (across ? "justify-self:center;" : string.Empty) + (down ? "align-self:center;" : string.Empty),
            ParentKind.Row or ParentKind.Wrap => down ? "align-self:center;" : string.Empty,
            _ => string.Empty,
        };
    }

    /// <summary>Whether a viewbox's child, or anything it holds, reads the model for more than a color, which would change its size.</summary>
    private static bool Varies(Control child) =>
        child.GetLogicalDescendants().OfType<AvaloniaObject>().Prepend(child).Any(static element =>
            RegisteredProperties.Of(element.GetType()).Any(property => !Painted.Contains(property) && LocalBindings.Of(element, property) is not null));

    private static readonly HashSet<AvaloniaProperty> Painted =
    [
        TextElement.ForegroundProperty, Border.BackgroundProperty, Panel.BackgroundProperty, TemplatedControl.BackgroundProperty, Border.BorderBrushProperty,
        TemplatedControl.BorderBrushProperty, global::Avalonia.Controls.Shapes.Shape.FillProperty, global::Avalonia.Controls.Shapes.Shape.StrokeProperty, Visual.OpacityProperty,
    ];

    /// <summary>Whether a node of a viewbox's child leaves the child's size as Avalonia measured it: text, ids, styles, and bound colors.</summary>
    private static bool Unsized(IPlanNode node) =>
        node is LiteralNode or IdNode or SameIdNode or StateNode or PageStyleNode || (node is ValueNode { FormatSpec.Kind: "color" or "hex-color" or "shadow" });
}

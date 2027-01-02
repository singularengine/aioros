using System.Globalization;
using System.Text;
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
using Avalonia.VisualTree;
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

        var bound = context.Plan.Planning && context.Plan.ReadsModel(image, Image.SourceProperty);
        var learnedEmpty = image.Source is null && bound;
        var drawn = image.Source is not (null or Bitmap) && !bound ? Vectors.ImageSources.Of(image.Source) : null;
        if (image.Source is not Bitmap && !learnedEmpty && drawn is null)
        {
            if (bound)
            {
                context.Plan.Fail("Image.Source is bound to a value that is not a bitmap, without a converter from a value the plan can learn it by");
            }

            return;
        }

        if (bound && ImageFits.Sized(image))
        {
            context.Plan.Fail("an Image that covers its box only while it shrinks (Stretch UniformToFill, StretchDirection DownOnly) is bound to a bitmap, whose size decides how it fills its box");
        }

        var mark = context.Plan.Mark;
        context.Plan.Mark = null;
        var outer = BoundStyles.Outer(BoundStyles.Slots(image), outer: true);
        var slot = BoundStyles.Strip(context.OuterBox(image, parent), outer).Append(ImageSlots.Of(image, parent));
        context.Plan.Literal($"<span class=\"{CssValues.Join(context.Sheet.Class(BoxStyles.Centered(slot, context.Sheet), slot), context.Sheet.PassThrough(image.IsHitTestVisible))}\" style=\"");
        var size = WriteSize(context, image, drawn);
        if (outer.Count > 0)
        {
            context.Plan.Literal(";");
            BoundStyles.Write(context, image, outer);
        }

        context.Plan.Literal("\">");
        context.Wrapped.Add(image);
        context.Plan.Mark = mark;
        var style = context.Box(image, parent);
        style.Append(ImageFits.Fitted(image));
        style.Append(Sampling(image));
        WriteSource(context, image, drawn);
        context.Root(image, Unshrunk(context, image, size), style, attributes: false);
        context.Wrapped.Remove(image);
        context.Plan.Literal("></span>");
    }

    /// <summary>The source's size as the slot's <c>--iw</c> and <c>--ih</c>: a drawn or constant source's numbers, a bound one's from its bitmap's slot.</summary>
    private static Size? WriteSize(HtmlContext context, Image image, (string Source, Size Size)? drawn)
    {
        var known = drawn?.Size ?? (context.Plan.Planning && context.Plan.ReadsModel(image, Image.SourceProperty) ? null : (image.Source as Bitmap)?.Size);
        if (known is { } size)
        {
            context.Plan.Literal($"--iw:{CssValues.Num(size.Width)};--ih:{CssValues.Num(size.Height)}");
            return size;
        }

        context.Plan.Literal("--iw:");
        context.Plan.Value(image, Image.SourceProperty, ValueFormat.ImageWidth);
        context.Plan.Literal(";--ih:");
        context.Plan.Value(image, Image.SourceProperty, ValueFormat.ImageHeight);
        return null;
    }

    /// <summary>The class that shows a shrinking cover's source at its own size in a slot larger than it (<see cref="ImageFits.Unshrunk"/>).</summary>
    private static string? Unshrunk(HtmlContext context, Image image, Size? size)
    {
        if (!ImageFits.Sized(image) || size is not { } known)
        {
            return null;
        }

        var name = "iu" + CssValues.Hash(CssValues.Num(known.Width) + "x" + CssValues.Num(known.Height));
        context.Sheet.AddRule(name, ImageFits.Unshrunk(name, known.Width, known.Height));
        return name;
    }

    /// <summary>
    /// How the image's pixels are sampled when it is scaled: <c>BitmapInterpolationMode.None</c>, its own or the nearest
    /// ancestor's that sets one (Avalonia pushes a visual's render options to what it draws inside), is Skia's nearest
    /// neighbour, CSS's <c>pixelated</c>; the other modes are filtered, as the browser filters by default.
    /// </summary>
    private static string Sampling(Image image)
    {
        for (Visual? visual = image; visual is not null; visual = visual.GetVisualParent())
        {
            if (RenderOptions.GetBitmapInterpolationMode(visual) is var mode && mode != BitmapInterpolationMode.Unspecified)
            {
                return mode == BitmapInterpolationMode.None ? "image-rendering:pixelated;" : string.Empty;
            }
        }

        return string.Empty;
    }

    /// <summary>The element's source and size: a bitmap's from its slot, another image's as it is drawn (<see cref="Vectors.ImageSources"/>).</summary>
    private static void WriteSource(HtmlContext context, Image image, (string Source, Size Size)? drawn)
    {
        if (drawn is var (source, size))
        {
            context.Plan.Literal($"<img src=\"{CssValues.Encode(source)}\" alt=\"{CssValues.Encode(AutomationProperties.GetName(image))}\" width=\"{CssValues.Num(size.Width)}\" height=\"{CssValues.Num(size.Height)}\"");
            return;
        }

        context.Plan.Literal("<img src=\"");
        context.Plan.Value(image, Image.SourceProperty, ValueFormat.ImageSource);
        context.Plan.Literal($"\" alt=\"{CssValues.Encode(AutomationProperties.GetName(image))}\" width=\"");
        context.Plan.Value(image, Image.SourceProperty, ValueFormat.ImageWidth);
        context.Plan.Literal("\" height=\"");
        context.Plan.Value(image, Image.SourceProperty, ValueFormat.ImageHeight);
        context.Plan.Literal("\"");
    }

    /// <summary>The source an image's bitmap is shown from (<see cref="ServedImages.Source"/>), empty for no bitmap.</summary>
    public static string Source(object? value) => value is Bitmap bitmap ? ServedImages.Source(bitmap) : string.Empty;

    /// <summary>The width of an image's bitmap in device-independent pixels, the <c>width</c> of its <c>&lt;img&gt;</c>.</summary>
    public static string Width(object? value) => value is Bitmap bitmap ? CssValues.Num(bitmap.Size.Width) : "0";

    /// <summary>The height of an image's bitmap in device-independent pixels, the <c>height</c> of its <c>&lt;img&gt;</c>.</summary>
    public static string Height(object? value) => value is Bitmap bitmap ? CssValues.Num(bitmap.Size.Height) : "0";

    /// <summary>
    /// Whether a library's attached property is one this writer writes itself: AsyncImageLoader's <c>ImageLoader.Source</c>,
    /// an image's address, which its <c>&lt;img&gt;</c> writes as an encoded slot for any value (MEDIA-09, MEDIA-297).
    /// </summary>
    public static bool Writes(AvaloniaProperty property) => property == AsyncImageLoader.ImageLoader.SourceProperty;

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

        if (Varies(child) || context.Flags.Framed || ViewboxSizes.Bound(viewbox) || ViewboxSizes.Floored(viewbox))
        {
            WriteFitted(context, viewbox, child, parent);
            return;
        }

        child.Measure(Size.Infinity);
        var size = child.DesiredSize;
        var style = context.Box(viewbox, parent, size: false);
        style.Append(viewbox.Stretch == Stretch.None
            ? string.Create(CultureInfo.InvariantCulture, $"width:{CssValues.Px(size.Width)};height:{CssValues.Px(size.Height)};")
            : ViewboxSizes.Of(viewbox, size, parent));
        var preserve = viewbox.Stretch switch
        {
            Stretch.Fill => "none",
            Stretch.UniformToFill => "xMidYMid slice",
            _ => "xMidYMid meet",
        };
        var width = CssValues.Num(size.Width);
        var height = CssValues.Num(size.Height);
        context.Plan.Literal($"<svg viewBox=\"0 0 {width} {height}\" preserveAspectRatio=\"{preserve}\"");
        context.Root(viewbox, null, style, attributes: false);
        context.Sheet.AddRule(RoundedLayout, RoundedRule);
        context.Plan.Literal($"><foreignObject class=\"c {RoundedLayout}\" width=\"{width}\" height=\"{height}\">");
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
    /// A viewbox whose size changes with each model or each width, because its child shows the model's values, the model
    /// binds its lengths or a container query restyles it, or whose minimum is in a room only the browser knows: the child
    /// at its own size in a box the fit module scales it in (<c>data-aioros-fit</c>: the stretch, the stretch direction,
    /// how each axis gets its room, and the alignment), as Avalonia scales it into the room it measures it with and places
    /// it in its slot. A box with a length of its own is
    /// drawn at its scaled child's size, aligned in that length (<c>Viewbox.ArrangeOverride</c> returns the scaled size
    /// and <c>Layoutable.ArrangeCore</c> aligns it), while its length stays its footprint.
    /// </summary>
    private static void WriteFitted(HtmlContext context, Viewbox viewbox, Control child, ParentKind parent)
    {
        var style = context.Box(viewbox, parent);
        var across = Room(viewbox.Width, MeasureRoom.Unbounded(viewbox, horizontal: true) || ViewboxSizes.Docked(viewbox, horizontal: true), viewbox.HorizontalAlignment == HorizontalAlignment.Stretch && StretchesAcross(parent));
        var down = Room(viewbox.Height, MeasureRoom.Unbounded(viewbox, horizontal: false) || ViewboxSizes.Docked(viewbox, horizontal: false), viewbox.VerticalAlignment == VerticalAlignment.Stretch && StretchesDown(parent));
        var main = parent switch
        {
            ParentKind.Column or ParentKind.Single => down,
            ParentKind.Row or ParentKind.Wrap => across,
            _ => 'g',
        };
        style.Append("position:relative;pointer-events:none;").Append(main is 'f' or 'a' ? "flex:none;" : string.Empty);
        if (viewbox.Stretch == Stretch.None)
        {
            WriteUnscaled(context, viewbox, child, style, across, down);
            return;
        }

        var fit = FitOf(viewbox, across, down);
        context.Sheet.AddRule(FittedChild, $".{FittedChild}{{position:absolute;left:0;top:0;width:max-content;display:flex;flex-direction:column;transform-origin:0 0;pointer-events:auto}}\n");
        if (context.Flags.Framed)
        {
            style.Append(CultureInfo.InvariantCulture, $"{FitProperty}:{fit};");
        }

        context.Plan.Literal("<div");
        context.Root(viewbox, null, style, attributes: false);
        var clipped = Clipping.Clips(viewbox) ? " " + ClippedChild : string.Empty;
        if (Clipping.Clips(viewbox))
        {
            context.Sheet.AddRule(ClippedChild, $".{ClippedChild}{{overflow:clip}}\n");
        }

        context.Sheet.AddRule(RoundedLayout, RoundedRule);
        context.Plan.Literal($" data-aioros-fit=\"{(context.Flags.Framed ? FromStyle : fit)}\"><div class=\"{FittedChild} {RoundedLayout}{clipped}\">");
        context.Write(child, ParentKind.Single);
        context.Plan.Literal("</div></div>");
    }

    private static string FitOf(Viewbox viewbox, char across, char down) =>
        string.Join(' ',
            viewbox.Stretch switch { Stretch.None => "n", Stretch.Fill => "f", Stretch.UniformToFill => "c", _ => "u" },
            viewbox.StretchDirection switch { StretchDirection.UpOnly => "u", StretchDirection.DownOnly => "d", _ => "b" },
            across.ToString(),
            down.ToString(),
            viewbox.HorizontalAlignment switch { HorizontalAlignment.Left => "0", HorizontalAlignment.Right => "1", _ => "0.5" },
            viewbox.VerticalAlignment switch { VerticalAlignment.Top => "0", VerticalAlignment.Bottom => "1", _ => "0.5" })
        + Stacked(viewbox, down);

    private const string FittedChild = "vbf";

    /// <summary>
    /// The class of what a viewbox scales, whose HTML elements lay out in whole pixels: Avalonia measures the child at its own
    /// size and rounds every desired size up to a whole pixel of the window's scaling, not the viewbox's
    /// (<c>Layoutable.MeasureCore</c>, <c>LayoutHelper.RoundLayoutSizeUp</c>), so a fraction the browser keeps grows by the
    /// scale; an automatic width rounds up and a stretched one keeps its slot's (CSS Values 5 <c>calc-size()</c>), and a
    /// class's own width wins over the rule, which has none of its own (<c>:where()</c>).
    /// </summary>
    private const string RoundedLayout = "vbr";

    private const string RoundedRule = ":where(.vbr :is(div,span,label,button,a,input,select,textarea,ul,ol,li,menu,details,summary,section,nav,aside,header,footer,fieldset,legend,progress,meter,output,p,hr)){width:calc-size(auto,round(up,size,1px))}\n";

    /// <summary>
    /// The custom property that carries a fitted viewbox's fit inside a container query or a flagged panel, where its
    /// lengths, limits and alignment differ by state: CSS varies the box's rule under each <c>@container</c>, so every
    /// state writes the same element and the fit module reads the state's fit from the box's computed style, marked by
    /// <see cref="FromStyle"/> in the attribute.
    /// </summary>
    private const string FitProperty = "--aioros-fit";

    private const string FromStyle = "v";

    /// <summary>
    /// The class that clips a fitted child to its own box, which the fit module scales to the viewbox's: Avalonia's
    /// <c>Viewbox</c> clips by default (<c>ClipToBoundsProperty.OverrideDefaultValue&lt;Viewbox&gt;(true)</c>) at the bounds
    /// it arranges, the child's size scaled, so what the child draws past its edges (Dockside's river cap) is hidden.
    /// </summary>
    private const string ClippedChild = "vbc";

    /// <summary>
    /// The room a fitted viewbox's height gets below the width at which a grid it fills stacks its cells, when it is not the
    /// room it gets above: the breakpoint and <c>f</c> (none, as Avalonia measures a stack's children), or <c>g</c> for a
    /// viewbox with a height of its own; nothing where no stacking grid gives it its height.
    /// </summary>
    private static string Stacked(Viewbox viewbox, char down) =>
        MeasureRoom.StackedBelow(viewbox) is var below && !double.IsNaN(below) && Room(viewbox.Height, unbounded: true, stretched: false) is var stacked && stacked != down
            ? string.Create(CultureInfo.InvariantCulture, $" {CssValues.Num(below)} {stacked}")
            : string.Empty;

    /// <summary>
    /// An unstretched viewbox, which scales its child by 1 whatever its size: no script, the child at its own size in a
    /// flex box aligned as the slot places it, a child larger than its room kept at the box's corner (<c>safe</c>), as
    /// Avalonia arranges an overflowing child from its origin.
    /// </summary>
    private static void WriteUnscaled(HtmlContext context, Viewbox viewbox, Control child, StringBuilder style, char across, char down)
    {
        style.Append("display:flex;");
        style.Append(across is 'g' or 'r' ? $"justify-content:safe {Place(viewbox.HorizontalAlignment == HorizontalAlignment.Left ? 0 : viewbox.HorizontalAlignment == HorizontalAlignment.Right ? 2 : 1)};" : string.Empty);
        style.Append(down is 'g' or 'r' ? $"align-items:safe {Place(viewbox.VerticalAlignment == VerticalAlignment.Top ? 0 : viewbox.VerticalAlignment == VerticalAlignment.Bottom ? 2 : 1)};" : "align-items:flex-start;");
        context.Sheet.AddRule(UnscaledChild, $".{UnscaledChild}{{flex:none;width:max-content;display:flex;flex-direction:column;pointer-events:auto}}\n");
        context.Plan.Literal("<div");
        context.Root(viewbox, null, style, attributes: false);
        context.Plan.Literal($"><div class=\"{UnscaledChild}\">");
        context.Write(child, ParentKind.Single);
        context.Plan.Literal("</div></div>");
    }

    private static string Place(int side) => side switch { 0 => "flex-start", 2 => "flex-end", _ => "center" };

    private const string UnscaledChild = "vbn";

    /// <summary>
    /// How a fitted viewbox gets its room along an axis: <c>g</c> its own length; <c>f</c> none, Avalonia measuring it
    /// with unbounded room there, so it takes the scaled child's length; <c>r</c> its slot, which the web stretches it
    /// over as Avalonia's stretched alignment does, the child aligned inside; <c>a</c> its slot, which the fit module
    /// measures and gives it as much of as the scaled child takes, its alignment placing it.
    /// </summary>
    private static char Room(double length, bool unbounded, bool stretched) =>
        !double.IsNaN(length) ? 'g' : unbounded ? 'f' : stretched ? 'r' : 'a';

    /// <summary>Whether the web stretches a stretched child over its slot's width in this parent, as Avalonia does.</summary>
    private static bool StretchesAcross(ParentKind parent) =>
        parent is ParentKind.Column or ParentKind.Single or ParentKind.Grid or ParentKind.Overlay or ParentKind.Dock or ParentKind.Uniform;

    /// <summary>Whether the web stretches a stretched child over its slot's height in this parent, as Avalonia does.</summary>
    private static bool StretchesDown(ParentKind parent) =>
        parent is ParentKind.Single or ParentKind.Row or ParentKind.Grid or ParentKind.Overlay or ParentKind.Dock or ParentKind.Uniform;

    /// <summary>Whether a viewbox's child, or anything it holds, reads the model for more than a color, which would change its size.</summary>
    private static bool Varies(Control child) =>
        child.GetLogicalDescendants().OfType<AvaloniaObject>().Prepend(child).Any(static element =>
            RegisteredProperties.Of(element.GetType()).Any(property => !Painted.Contains(property) && LocalBindings.Of(element, property) is not null));

    private static readonly HashSet<AvaloniaProperty> Painted =
    [
        TextElement.ForegroundProperty, Border.BackgroundProperty, Panel.BackgroundProperty, TemplatedControl.BackgroundProperty, Border.BorderBrushProperty,
        TemplatedControl.BorderBrushProperty, global::Avalonia.Controls.Shapes.Shape.FillProperty, global::Avalonia.Controls.Shapes.Shape.StrokeProperty, Visual.OpacityProperty,
    ];

    /// <summary>Whether a node of a viewbox's child leaves the child's size as Avalonia measured it: text, ids, styles, and bound colors and paints (MEDIA-283).</summary>
    private static bool Unsized(IPlanNode node) =>
        node is LiteralNode or IdNode or SameIdNode or StateNode or PageStyleNode || (node is ValueNode { FormatSpec.Kind: "color" or "hex-color" or "shadow" or "svg-paint" or "svg-paint-defs" });
}

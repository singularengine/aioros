using System.Globalization;
using System.Text;
using Aioros.Markup;
using Aioros.Avalonia.Html.Panels;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Diagnostics;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Templates;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

internal static class BoxStyles
{
    public static StringBuilder Box(Control control, ParentKind parent, IReadOnlySet<string> animated, bool size = true)
    {
        var style = new StringBuilder();
        Margin(style, control, parent);
        if (size)
        {
            Size(style, control);
        }

        if (Web.GetAspectRatio(control) is var ratio && double.IsFinite(ratio) && ratio > 0)
        {
            style.Append(CultureInfo.InvariantCulture, $"aspect-ratio:{CssValues.Num(ratio)};");
            style.Append(Spans(control, parent) is { } slot ? $"width:{slot};" : string.Empty);
        }

        if (control.MinWidth > 0 && !LocalBindings.IsBound(control, Layoutable.MinWidthProperty))
        {
            style.Append(CultureInfo.InvariantCulture, $"min-width:{CssValues.Px(control.MinWidth)};");
            style.Append(BoxOverhangs.Overhang(control, parent));
        }

        if (!LocalBindings.IsBound(control, Layoutable.MaxWidthProperty) && Bounded(control, parent) is { } bound)
        {
            style.Append(CultureInfo.InvariantCulture, $"max-width:{bound};");
        }

        style.Append(control.MinHeight > 0 && (!SizesOwnHeight(control) || double.IsFinite(control.MaxHeight)) && !LocalBindings.IsBound(control, Layoutable.MinHeightProperty) ? $"min-height:{CssValues.Px(control.MinHeight)};" : string.Empty);
        style.Append(double.IsFinite(control.MaxHeight) && !LocalBindings.IsBound(control, Layoutable.MaxHeightProperty) ? $"max-height:{CssValues.Px(control.MaxHeight)};" : string.Empty);
        Effects(style, control, animated);
        Placement(style, control, parent);
        style.Append(EffectStyles.Lines(control));
        style.Append(Variants.ContainerQueries.Box(control));
        return style;
    }

    /// <summary>
    /// Whether the control's writer holds its height to its minimum itself, from its parts' looks (a check mark, a field's
    /// line, a button's frame), so the box leaves <c>MinHeight</c> to it unless a <c>MaxHeight</c> could cap it, which the
    /// minimum wins over, as in Avalonia's <c>MeasureCore</c>.
    /// </summary>
    private static bool SizesOwnHeight(Control control) =>
        control is Button or SplitButton or ButtonSpinner or CheckBox or RadioButton or ComboBox or TextBox or DatePicker or TimePicker or Slider or GridSplitter or ListBoxItem or TreeViewItem;

    /// <summary>
    /// The control's whole box in its parent, for the element that holds the control and what Avalonia draws inside it
    /// beside its own part (a field's validation messages): its margin, size and size limits, opacity, transform, clip,
    /// z-index, alignment and place.
    /// </summary>
    public static StringBuilder Outer(Control control, ParentKind parent, IReadOnlySet<string> animated)
    {
        var style = new StringBuilder();
        Margin(style, control, parent);
        Size(style, control);
        if (control.MinWidth > 0)
        {
            style.Append(CultureInfo.InvariantCulture, $"min-width:{CssValues.Px(control.MinWidth)};");
        }

        if (Bounded(control, parent) is { } bound)
        {
            style.Append(CultureInfo.InvariantCulture, $"max-width:{bound};");
        }

        style.Append(control.MinHeight > 0 ? $"min-height:{CssValues.Px(control.MinHeight)};" : string.Empty);
        style.Append(double.IsFinite(control.MaxHeight) ? $"max-height:{CssValues.Px(control.MaxHeight)};" : string.Empty);
        Effects(style, control, animated);
        Placement(style, control, parent);
        return style;
    }

    /// <summary>
    /// The control's size where it is fixed before the browser lays it out, its width and height; empty otherwise. Never
    /// its bounds, which depend on whether something laid the page out before it was written, so a plan and a render
    /// would differ.
    /// </summary>
    public static Size Sized(Control control) =>
        control.Width > 0 && control.Height > 0 ? new Size(control.Width, control.Height) : default;

    /// <summary>
    /// A background under a gradient border: the fill clipped to the padding box over the border's gradient on the border
    /// box, so the transparent border shows the gradient with the corner radii kept; null without both.
    /// </summary>
    public static string? Layered(string? fill, string? border) => fill is null || border is null
        ? null
        : $"{(fill.Contains("gradient(", StringComparison.Ordinal) || fill.StartsWith("url(", StringComparison.Ordinal) ? fill : $"linear-gradient({fill},{fill})")} padding-box,{border} border-box";

    /// <summary>
    /// The mask that keeps a box's border band and drops its padding box, so a gradient on its border box is a ring with
    /// the box's corner radii, inside and out, where a border image keeps square corners.
    /// </summary>
    public const string RingMask = "mask:linear-gradient(#000 0 0) padding-box exclude,linear-gradient(#000 0 0);";

    /// <summary>
    /// The gradient of a rounded border around no fill, which a border image cannot draw (CSS ignores the corner radii of
    /// a border image) and its element draws as a ring (<see cref="Ring"/>); null for any other border.
    /// </summary>
    public static string? RingGradient(IBrush? background, IBrush? border, Thickness thickness, CornerRadius radius, Size size = default) =>
        radius != default && thickness != default && CssValues.Paint(background, size) is null && CssValues.Brush(border) is null ? CssGradients.Of(border, size) : null;

    /// <summary>
    /// The rule of a ring drawn over its element's border band, by a <c>::before</c> layer as large as the border box
    /// with the element's corner radii, masked to the band, so the element's children are not masked.
    /// </summary>
    public static string Ring(string name, string gradient, Thickness thickness) =>
        $".{name}::before{{content:\"\";position:absolute;inset:{Edges(new Thickness(-thickness.Left, -thickness.Top, -thickness.Right, -thickness.Bottom))};padding:{Edges(thickness)};border-radius:inherit;background:{gradient} border-box;{RingMask.Replace("padding-box", "content-box", StringComparison.Ordinal)}pointer-events:none}}\n";

    public static void Fill(StringBuilder style, IBrush? background, IBrush? border, Thickness thickness, CornerRadius radius, Thickness padding, bool resetBorder = true, Size size = default, bool ringed = false)
    {
        var fill = CssValues.Paint(background, size);
        var gradient = thickness != default && CssValues.Brush(border) is null ? CssGradients.Of(border, size) : null;
        if (Layered(fill, gradient) is { } layers)
        {
            style.Append(CultureInfo.InvariantCulture, $"background:{layers};");
        }
        else if (fill is not null)
        {
            style.Append(CultureInfo.InvariantCulture, $"background:{fill};");
        }

        if (thickness != default)
        {
            style.Append(CultureInfo.InvariantCulture, $"border-color:{CssValues.Brush(border) ?? "transparent"};border-width:{Rounded(thickness)};border-style:solid;");
            style.Append(gradient is not null && fill is null && !(ringed && radius != default) ? $"border-image:{gradient} 1;" : string.Empty);
            style.Append(SeeThroughEdges.HalfInset(background, border, thickness));
        }
        else if (resetBorder)
        {
            style.Append("border-width:0;");
        }

        if (radius != default)
        {
            style.Append(CultureInfo.InvariantCulture, $"border-radius:{Corners(radius)};");
        }

        if (padding != default)
        {
            style.Append(CssValues.Padding(padding));
        }
    }

    /// <summary>The font; a size of NaN leaves the size to the element's own style, where a bound size goes.</summary>
    public static void Font(StringBuilder style, double size, FontWeight weight, IBrush? foreground) => Font(style, size, weight, foreground, default);

    /// <summary>A text's font and foreground, a gradient foreground painted through its glyphs over <paramref name="box"/> (MOTION-25).</summary>
    public static void Font(StringBuilder style, double size, FontWeight weight, IBrush? foreground, Size box)
    {
        style.Append(double.IsNaN(size) ? string.Empty : $"font-size:{CssValues.Px(size)};");
        style.Append(CultureInfo.InvariantCulture, $"font-weight:{(int)weight};");
        if (CssValues.Brush(foreground) is { } color)
        {
            style.Append(CultureInfo.InvariantCulture, $"color:{color};");
        }
        else if (CssGradients.Of(foreground, box) is { } gradient)
        {
            style.Append(CultureInfo.InvariantCulture, $"background:{gradient};background-clip:text;-webkit-background-clip:text;color:transparent;-webkit-text-fill-color:transparent;");
        }
    }

    /// <summary>
    /// A border's widths as Avalonia lays them out with layout rounding (<c>Border.LayoutThickness</c>,
    /// <c>LayoutHelper.RoundLayoutValue</c>): at a scale of 1 a fractional side is rounded half to even, so a 0.5 px
    /// side is dropped (Stitch's chart cells), where a browser draws it as a hairline; at a higher resolution, where
    /// the base styles clear <c>--aioros-1x</c>, the side keeps its width. Whole widths are written as they are.
    /// </summary>
    public static string Rounded(Thickness thickness) =>
        $"{Rounded(thickness.Top)} {Rounded(thickness.Right)} {Rounded(thickness.Bottom)} {Rounded(thickness.Left)}";

    private static string Rounded(double side) => Math.Abs(side - Math.Round(side)) < 1e-9
        ? CssValues.Px(side)
        : $"calc(var(--aioros-1x,1)*{CssValues.Px(Math.Round(side))} + (1 - var(--aioros-1x,1))*{CssValues.Px(side)})";

    public static string Edges(Thickness thickness) =>
        $"{CssValues.Px(thickness.Top)} {CssValues.Px(thickness.Right)} {CssValues.Px(thickness.Bottom)} {CssValues.Px(thickness.Left)}";

    public static string Corners(CornerRadius radius) =>
        $"{CssValues.Px(radius.TopLeft)} {CssValues.Px(radius.TopRight)} {CssValues.Px(radius.BottomRight)} {CssValues.Px(radius.BottomLeft)}";

    public static string Tracks(IEnumerable<GridLength> lengths)
    {
        var parts = lengths.Select(length => length.GridUnitType switch
        {
            GridUnitType.Auto => "auto",
            GridUnitType.Star => $"minmax(0,{CssValues.Num(length.Value)}fr)",
            _ => CssValues.Px(length.Value),
        }).ToList();
        return parts.Count == 0 ? "minmax(0,1fr)" : string.Join(' ', parts);
    }

    public static string Shadow(BoxShadows shadows) =>
        string.Join(',', Enumerable.Range(0, shadows.Count).Select(index => shadows[index]).Select(shadow =>
            $"{(shadow.IsInset ? "inset " : string.Empty)}{CssValues.Px(shadow.OffsetX)} {CssValues.Px(shadow.OffsetY)} {CssValues.Px(shadow.Blur)} {CssValues.Px(shadow.Spread)} {CssValues.Color(shadow.Color)}"));

    /// <summary>
    /// The control's largest width: its <c>MaxWidth</c>, and for a control aligned across its slot without a width of its
    /// own, never more than that slot, as Avalonia's <c>ArrangeCore</c> arranges it at the smaller of its slot and its
    /// desired size, where CSS would grow it to its widest child; the content of a scroll viewer, arranged at its extent,
    /// keeps its own, and so does a control measured with unbounded room, whose slot is as wide as it desires (LAYOUT-294).
    /// A bound margin, written inline, is not taken from the slot, so the class stays the same for every model.
    /// </summary>
    private static string? Bounded(Control control, ParentKind parent)
    {
        var max = double.IsInfinity(control.MaxWidth) ? null : CssValues.Px(control.MaxWidth);
        if (control.HorizontalAlignment == HorizontalAlignment.Stretch || !double.IsNaN(control.Width) || ScrolledOn(control, across: true)
            || parent is not (ParentKind.Column or ParentKind.Single or ParentKind.Overlay or ParentKind.Dock or ParentKind.Uniform or ParentKind.Grid))
        {
            return max ?? (ScrolledOn(control, across: true) ? null : PanelRooms.Clamp(control, parent));
        }

        var slot = Slot(control);
        return Writers.MeasureRoom.Unbounded(control, horizontal: true) ? max : max is null ? slot : $"min({max},{slot})";
    }

    /// <summary>
    /// The width of a control keeping a ratio (<c>a:Web.AspectRatio</c>) that is aligned in its slot without a width of
    /// its own: the slot, which its own layout measures as its width (Radix's <c>width:100%</c> wrapper), where CSS would
    /// shrink it to its empty content; null otherwise.
    /// </summary>
    private static string? Spans(Control control, ParentKind parent) =>
        control.HorizontalAlignment != HorizontalAlignment.Stretch && double.IsNaN(control.Width) && !ScrolledOn(control, across: true)
        && parent is ParentKind.Column or ParentKind.Single or ParentKind.Overlay or ParentKind.Dock or ParentKind.Uniform or ParentKind.Grid
            ? Slot(control)
            : null;

    /// <summary>The width of a control's slot inside its margins, as Avalonia's <c>Layoutable.ArrangeCore</c> deflates the slot by the margin before it arranges the control.</summary>
    public static string Slot(Control control)
    {
        var sides = BoundStyles.Margin(control) ? 0 : control.Margin.Left + control.Margin.Right;
        return sides == 0 ? "100%" : $"calc(100% - {CssValues.Px(sides)})";
    }

    /// <summary>Whether a stretched control is centered in its slot by its <c>MaxWidth</c> (or its minimum, where it wins, as <c>MinMax</c> clamps): not one with a width of its own, which its alignment centers, nor a viewbox's child, arranged at its own size.</summary>
    public static bool CentersByMaxWidth(Control control) =>
        !double.IsInfinity(control.MaxWidth) && double.IsNaN(control.Width) && control.HorizontalAlignment == HorizontalAlignment.Stretch && !InStack(control) && !SelfAlignment.Fitted(control);

    /// <summary>
    /// Whether the control sits in a horizontal stack or wrap panel, directly or as an item's content, whose slot is only
    /// as wide as the control desires (Avalonia's <c>StackPanel</c> measures a horizontal stack's children with an infinite
    /// width), so a <c>MaxWidth</c> never leaves room to center it in.
    /// </summary>
    private static bool InStack(Control control)
    {
        var parent = control.GetVisualParent();
        parent = parent is global::Avalonia.Controls.Presenters.ContentPresenter presenter ? presenter.GetVisualParent() : parent;
        return parent is StackPanel { Orientation: Orientation.Horizontal } or WrapPanel { Orientation: Orientation.Horizontal };
    }

    private static void Margin(StringBuilder style, Control control, ParentKind parent)
    {
        var margin = control.Margin;
        var center = CentersByMaxWidth(control) && !(parent is ParentKind.Overlay or ParentKind.Dock or ParentKind.Uniform or ParentKind.Grid && SelfAlignment.CentersInCell(control));
        if ((margin == default && !center) || BoundStyles.Margin(control))
        {
            return;
        }

        var right = center ? "auto" : CssValues.Px(margin.Right);
        var left = center ? Centered(margin, Math.Max(control.MaxWidth, control.MinWidth)) : CssValues.Px(margin.Left);
        style.Append(CssValues.Margin(control, CssValues.Px(margin.Top), right, CssValues.Px(margin.Bottom), left));
        if (center)
        {
            var sides = margin.Left + margin.Right;
            style.Append(sides == 0 ? "width:100%;" : $"width:calc(100% - {CssValues.Px(sides)});");
        }
    }

    /// <summary>
    /// The left margin of a stretched control no wider than its <c>MaxWidth</c>, as Avalonia's layout places it: its slot
    /// is the parent's width less its margins and it is centered in that slot, so equal margins are <c>auto</c> and
    /// unequal ones the larger of the left margin and the offset that centers it in the slot.
    /// </summary>
    private static string Centered(Thickness margin, double maxWidth) =>
        Math.Abs(margin.Left - margin.Right) < 0.01 ? "auto" : $"max({CssValues.Px(margin.Left)},calc((100% - {CssValues.Px(maxWidth + margin.Right - margin.Left)}) / 2))";

    public static void Size(StringBuilder style, Control control)
    {
        if (!double.IsNaN(control.Width) && !LocalBindings.IsBound(control, Layoutable.WidthProperty))
        {
            style.Append(CultureInfo.InvariantCulture, $"width:{CssValues.Px(control.Width)};");
        }

        if (!double.IsNaN(control.Height) && !LocalBindings.IsBound(control, Layoutable.HeightProperty))
        {
            style.Append(CultureInfo.InvariantCulture, $"height:{CssValues.Px(control.Height)};");
        }
    }

    /// <summary>
    /// A settled render transform as CSS: transform operations a <c>TransformOperationsTransition</c> eases as their functions
    /// (<c>scaleX(0)</c> as <c>scale(0,1)</c>), which a transition interpolates function by function as Avalonia's does,
    /// where a matrix that cannot be inverted, a scale to zero, cannot be decomposed and so changes at once (CSS Transforms 2,
    /// interpolation of matrices); any other transform as its matrix.
    /// </summary>
    private static string Settled(Control control, Matrix settled) =>
        control.RenderTransform is global::Avalonia.Media.Transformation.TransformOperations operations && operations.Value == settled
            && control.Transitions?.Any(static transition => transition is global::Avalonia.Animation.TransformOperationsTransition { Property: var property } && property == Visual.RenderTransformProperty) == true
                ? CssValues.Transform(operations)
                : CssValues.Matrix(settled);

    private static void Effects(StringBuilder style, Control control, IReadOnlySet<string> animated)
    {
        var opacity = Entrances.Opacity(control);
        if (opacity < 1 && !animated.Contains("opacity") && !BoundStyles.Opacity(control))
        {
            style.Append(CultureInfo.InvariantCulture, $"opacity:{CssValues.Num(opacity)};");
        }

        EffectStyles.Append(style, control, animated);
        var bound = BoundStyles.Transform(control);
        var settled = Entrances.Matrix(control.RenderTransform);
        if ((bound || settled is { IsIdentity: false }) && control.Parent is not LayoutTransformControl)
        {
            style.Append(bound || animated.Contains(MotionStyles.Members) ? string.Empty : $"transform:{MirroredFlows.Transform(Settled(control, settled!.Value), MirroredFlows.Mirrored(control))};");
            style.Append(MirroredFlows.OriginOf(control, MirroredFlows.Mirrored(control)));
        }

        style.Append(Clipping.Box(control));
        style.Append(Layer(control));
    }

    /// <summary>The control's <c>z-index</c>: its <c>ZIndex</c>, or the layer it is lifted to (<see cref="Lifted"/>); none when the model binds it, written in its inline style.</summary>
    private static string Layer(Control control) =>
        BoundStyles.Layer(control) ? string.Empty
        : control.ZIndex != 0 ? $"z-index:{control.ZIndex.ToString(CultureInfo.InvariantCulture)};"
        : Lifted(control) ? LiftedLayerOf(control) : string.Empty;

    /// <summary>
    /// The z-index of a panel's children when one of them has a render transform (one not the identity, set on it, or
    /// one the app's styles set or animate): CSS paints a transformed element over the siblings after it that are not positioned, where Avalonia paints
    /// children in their order, so each child is lifted to the transformed one's layer (0, which a grid's or a flex box's
    /// item takes without <c>position</c>), where the browser paints them in their order too (LAYOUT-104), as it does for an
    /// a canvas that places boxes or an items control whose items one places, whose positioned boxes CSS paints over later
    /// siblings too (MEDIA-27, MEDIA-28); the child that is
    /// or holds the focused element takes 1 there, so no later sibling covers its focus ring (<see cref="FocusLayer"/>,
    /// LAYOUT-105).
    /// </summary>
    private static bool Lifted(Control control) =>
        control.GetVisualParent() is Panel panel and not Canvas && (panel.Children.Any(child => child.ZIndex == 0 && (Moves(child) || Panels.CanvasPlacement.Raises(child) || Layered(child) || (Overlaps(panel) && Escapes(child)))) || Panels.SharedCells.Any(panel));

    /// <summary>
    /// Whether the panel's children may overlap, a grid's in their cells and a panel's in its one: what any of them holds
    /// that paints in the layer of positioned elements (<see cref="Escapes"/>) would otherwise paint over the siblings after
    /// it, where Avalonia paints each child, and all it holds, in its own turn.
    /// </summary>
    private static bool Overlaps(Panel panel) => panel is Grid || panel.GetType() == typeof(Panel);

    /// <summary>
    /// Whether something the control holds paints in the layer of positioned elements, which CSS paints after the boxes that
    /// are not positioned whatever their order: a transformed, layered or placed box, a canvas, or a box given a layer, among
    /// the content it shows (its logical descendants, not the parts of a template a writer writes as it chooses), a list's
    /// among its panel and what its item templates set, each built on its own: never what the model's items happen to be or
    /// show (none in an empty list, a look a state gives a checked toggle), so every model's page lifts the same children.
    /// </summary>
    private static bool Escapes(Control control) => Escapes(control, inItem: false);

    private static bool Escapes(Control control, bool inItem) =>
        control is ItemsControl items
            ? items.ItemsPanelRoot is Canvas || ItemTemplates(items).Any(template => template.Content is not null && template.Build(null) is { } built && Raised(built, inItem: true))
            : control.GetLogicalChildren().OfType<Control>().Any(held => Raised(held, inItem));

    /// <summary>
    /// The XAML templates a list's items may take: its own, or else every data template in its scope, whichever items the
    /// model gives; a template the app builds in code is not read, as it cannot be built without an item.
    /// </summary>
    private static IEnumerable<DataTemplate> ItemTemplates(ItemsControl items) =>
        (items.ItemTemplate is { } template
            ? [template]
            : items.GetSelfAndLogicalAncestors().OfType<IDataTemplateHost>().Where(static host => host.IsDataTemplatesInitialized).SelectMany(static host => host.DataTemplates)
                .Concat(Application.Current?.DataTemplates ?? [])).OfType<DataTemplate>();

    private static bool Raised(Control held, bool inItem) =>
        (held.IsVisible || MotionStyles.Shows(held)) && (held is Canvas || held.ZIndex != 0 || (inItem ? Set(held, Visual.RenderTransformProperty) && Moves(held) || Set(held, Visual.EffectProperty) && Layered(held) : Moves(held) || Layered(held)) || Escapes(held, inItem));

    private static bool Set(Control held, AvaloniaProperty property) => held.GetDiagnostic(property).Priority is not BindingPriority.StyleTrigger and not BindingPriority.Animation;

    /// <summary>
    /// The layer a lifted child takes: 0, rising to 1 while it is or holds the focused element so no later sibling beside it
    /// covers its focus ring (LAYOUT-105), except among children that overlap, where a later one (a modal over the page)
    /// covers the earlier ones whatever holds the focus, as Avalonia paints it (LAYOUT-111).
    /// </summary>
    private static string LiftedLayerOf(Control control) => control.GetVisualParent() is Panel panel && Overlaps(panel) ? "z-index:0;" : LiftedLayer;

    /// <summary>
    /// Whether the control's own element paints in the layer of positioned elements, as a transformed one does: a filter or
    /// a mask (MEDIA-43, MEDIA-44), its own or one a style a bound class would apply gives it (LAYOUT-115), or the positioned box a transitioning content control plays its page transition in,
    /// which holds what its template draws (LAYOUT-106). Lifted with its siblings, it is a stacking context of its own, so
    /// what it holds stays inside it and no lifted element of its content rises above a later sibling.
    /// </summary>
    private static bool Layered(Control control) =>
        EffectStyles.Filter(control.Effect) is not null || control.OpacityMask is not null || MotionStyles.Layers(control)
        || (control is TransitioningContentControl turning && Writers.PageWriters.Transition(turning.PageTransition, !turning.IsTransitionReversed) is not null);


    /// <summary>
    /// Whether the web may paint the control transformed: a render transform that is not the identity, set on it, or set
    /// or animated by the app's styles; a theme's identity transform that only its press scales (Fluent's button) is not,
    /// as a press shrinks it inside its box.
    /// </summary>
    private static bool Moves(Control control) =>
        control.RenderTransform is { } transform
        && (Entrances.Matrix(transform) is { IsIdentity: false } || (control.GetDiagnostic(Visual.RenderTransformProperty).Priority == BindingPriority.LocalValue && !Placeholder(transform)) || MotionStyles.Transforms(control));

    /// <summary>
    /// The transform group Avalonia's transform animator sets, at rest, on every control of the type a style's key frames
    /// animate whose transform was none: it draws nothing moved, and when a control is given one depends on when the style
    /// attaches, not on the app.
    /// </summary>
    private static bool Placeholder(ITransform transform) =>
        transform is TransformGroup { Children: [ScaleTransform, SkewTransform, RotateTransform, TranslateTransform, Rotate3DTransform] } group && group.Value.IsIdentity;

    /// <summary>The declaration of a lifted child (<see cref="Lifted"/>), its layer 0 at rest and 1 while it is or holds the focused element.</summary>
    public const string LiftedLayer = "z-index:var(--aioros-focus);";

    /// <summary>
    /// The rules a lifted child's layer reads, added once to a page that has one: a registered property that is not
    /// inherited, so a focused element's siblings keep 0, set to 1 on the focused element and every element holding it.
    /// </summary>
    public static StringBuilder FocusLayer(StringBuilder style, StyleSheet sheet)
    {
        if (style.ToString().Contains(LiftedLayer, StringComparison.Ordinal))
        {
            sheet.AddRule("aioros-focus", "@property --aioros-focus{syntax:\"<integer>\";inherits:false;initial-value:0}\n:focus-visible,:has(:focus-visible){--aioros-focus:1}\n");
        }

        return style;
    }

    /// <summary>
    /// The mark of the only child of a column centered in it with margins of its own (LAYOUT-212): Avalonia's
    /// <c>Layoutable.ArrangeCore</c> centers it in its slot less its margins, which CSS's auto margins replace. In a scroll
    /// viewer, whose slot grows past the viewport, the parent centers the margin box (LAYOUT-213); elsewhere auto margins
    /// and a relative shift of half the margins' difference place it, at a page's root too (LAYOUT-214).
    /// </summary>
    public const string CenteredMark = "--aioros-centered:1;";

    /// <summary>
    /// Takes the centered mark out of a box and gives its class, whose rule has its parent center its margin box
    /// (<c>justify-content:safe center</c>, at its top margin when it overflows); nothing for a box without it.
    /// </summary>
    public static string? Centered(StringBuilder style, StyleSheet sheet)
    {
        var at = style.ToString().IndexOf(CenteredMark, StringComparison.Ordinal);
        if (at < 0)
        {
            return BoxOverhangs.Aligned(style, sheet);
        }

        style.Remove(at, CenteredMark.Length);
        sheet.AddRule("mc", ":has(>.mc){justify-content:safe center}\n");
        return "mc";
    }

    private static void Placement(StringBuilder style, Control control, ParentKind parent)
    {
        switch (parent)
        {
            case ParentKind.Overlay:
                style.Append(Overlapped(control) ? "grid-area:1/1;isolation:isolate;" : "grid-area:1/1;");
                SelfAlignment.InCell(style, control);
                break;
            case ParentKind.Dock:
                style.Append(DockAreas.Area(control));
                SelfAlignment.InCell(style, control);
                break;
            case ParentKind.Relative:
                style.Append(RelativePlacement.Of(control));
                break;
            case ParentKind.Flex:
                style.Append(Panels.FlexBoxes.Item(control));
                break;
            case ParentKind.Column or ParentKind.Single:
                InColumn(style, control, parent);
                break;
            case ParentKind.Row or ParentKind.Wrap:
                InRow(style, control, parent);
                break;
            case ParentKind.Uniform:
                SelfAlignment.InCell(style, control);
                break;
            case ParentKind.Canvas:
                style.Append(Panels.CanvasPlacement.Of(control));
                break;
            case ParentKind.Arranged:
                style.Append(Panels.ArrangedPanels.Of(control));
                break;
            case ParentKind.Grid:
                var columns = Math.Max(1, GridOf(control)?.ColumnDefinitions.Count ?? 1);
                var rows = Math.Max(1, GridOf(control)?.RowDefinitions.Count ?? 1);
                var column = Math.Clamp(Grid.GetColumn(control), 0, columns - 1);
                var row = Math.Clamp(Grid.GetRow(control), 0, rows - 1);
                style.Append(CultureInfo.InvariantCulture, $"grid-column:{column + 1} / span {Math.Clamp(Grid.GetColumnSpan(control), 1, columns - column)};");
                style.Append(CultureInfo.InvariantCulture, $"grid-row:{row + 1} / span {Math.Clamp(Grid.GetRowSpan(control), 1, rows - row)};");
                SelfAlignment.InCell(style, control);
                break;
        }
    }

    /// <summary>
    /// The grid that places the control: the panel that holds it, which for an item of an <c>ItemsControl</c> whose
    /// panel is a <c>Grid</c> is that panel (its visual parent), not the items control (its logical parent).
    /// </summary>
    public static Grid? GridOf(Control control) => control.GetVisualParent() as Grid ?? control.Parent as Grid;

    /// <summary>The only child's stretch in a parent that bounds its height: its slot, never more (Tailwind's <c>flex-1 min-h-0</c>), or its content where the parent has no height.</summary>
    public const string Fills = "flex:1 1 0%;min-height:0;";

    /// <summary>The only child's stretch in a scroll viewer, which measures it with no height: at least the viewport, as tall as its content.</summary>
    public const string Grows = "flex:1 0 auto;";

    /// <summary>
    /// Whether the control is the content of a scroll viewer, which Avalonia measures with an infinite height, or a part of
    /// a scroll viewer's own template, which the web writes inside the viewer's element where the viewer scrolls them; or
    /// the child of a layout transform written in its place, as Kinship's zoomed tree is.
    /// </summary>
    private static bool Scrolled(Control control) =>
        control.TemplatedParent is global::Avalonia.Controls.ScrollViewer
        || (control.GetVisualParent() is LayoutTransformControl transform && Scrolled(transform))
        || control.GetVisualParent() is global::Avalonia.Controls.Presenters.ScrollContentPresenter
        || control.GetVisualParent() is global::Avalonia.Controls.Presenters.ContentPresenter { } presenter && presenter.GetVisualParent() is global::Avalonia.Controls.Presenters.ScrollContentPresenter;

    /// <summary>
    /// Whether the control is measured with an infinite width (<paramref name="across"/>) or height by the scroll viewer it
    /// is in: its content where the viewer scrolls on that axis, Avalonia's <c>ScrollContentPresenter.MeasureOverride</c>
    /// measuring the child with the viewport's size where a <c>Disabled</c> bar turns the axis off, so an aligned content is
    /// held to the viewport's width (a viewer's horizontal bar is <c>Disabled</c> by default, LAYOUT-236) and a stretched one
    /// fills its height (LAYOUT-269), as anywhere else. A viewbox measures its child with infinite room on both axes.
    /// </summary>
    private static bool ScrolledOn(Control control, bool across) =>
        SelfAlignment.Fitted(control)
        || control.TemplatedParent is global::Avalonia.Controls.ScrollViewer viewer && (across || Panels.ScrollFrames.Scrolls(viewer.VerticalScrollBarVisibility))
        || (control.GetVisualParent() is LayoutTransformControl transform && ScrolledOn(transform, across))
        || control.GetVisualParent() is global::Avalonia.Controls.Presenters.ScrollContentPresenter scroll && Scrolls(scroll, across)
        || control.GetVisualParent() is global::Avalonia.Controls.Presenters.ContentPresenter { } presenter && presenter.GetVisualParent() is global::Avalonia.Controls.Presenters.ScrollContentPresenter outer && Scrolls(outer, across);

    private static bool Scrolls(global::Avalonia.Controls.Presenters.ScrollContentPresenter presenter, bool across) =>
        across ? presenter.CanHorizontallyScroll : presenter.CanVerticallyScroll;

    /// <summary>
    /// A control's place across its column, aligned <c>safe</c> as a scroll viewer's content: Avalonia's scroll content
    /// presenter arranges its child at least as wide as the child wants, so a centered content wider than the viewer starts
    /// at the extent's left edge, where CSS would center it over both edges and cut its left part (LAYOUT-137).
    /// </summary>
    private static void InColumn(StringBuilder style, Control control, ParentKind parent)
    {
        if (!CentersByMaxWidth(control) && SelfAlignment.Horizontal(control) is { } align)
        {
            style.Append(CultureInfo.InvariantCulture, $"align-self:{(align != "flex-start" && Scrolled(control) ? "safe " : string.Empty)}{align};");
        }

        if (parent != ParentKind.Single)
        {
            return;
        }

        style.Append(Placed(control) switch
        {
            VerticalAlignment.Stretch when double.IsNaN(control.Height) => (ScrolledOn(control, across: false) ? Grows : Fills) + SelfAlignment.Held(control, Scrolled(control)),
            VerticalAlignment.Top => string.Empty,
            _ when SelfAlignment.Fitted(control) => string.Empty,
            VerticalAlignment.Bottom => BoundStyles.Margin(control) ? BoxOverhangs.Bottom(Scrolled(control)) : "margin-top:auto;",
            _ when Scrolled(control) && (control.Margin.Top != 0 || control.Margin.Bottom != 0 || BoundStyles.Margin(control)) => CenteredMark,
            _ when Math.Abs(control.Margin.Top - control.Margin.Bottom) > 0 && !BoundStyles.Margin(control) => $"margin-top:auto;margin-bottom:auto;position:relative;top:{CssValues.Px((control.Margin.Top - control.Margin.Bottom) / 2)};",
            _ => "margin-top:auto;margin-bottom:auto;",
        }).Append(BoxOverhangs.Down(control, Placed(control), Scrolled(control) || ScrolledOn(control, across: false))).Append(SelfAlignment.Within(control, Placed(control), ScrolledOn(control, across: false)));
    }

    /// <summary>
    /// A control's vertical place in its only parent: a content presenter's <c>VerticalContentAlignment</c> where it is
    /// not stretched (Avalonia's <c>ContentPresenter</c> arranges its child at its desired height there), else its own.
    /// </summary>
    private static VerticalAlignment Placed(Control control) =>
        control.GetVisualParent() is global::Avalonia.Controls.Presenters.ContentPresenter { VerticalContentAlignment: not VerticalAlignment.Stretch and var content }
        && control.VerticalAlignment == VerticalAlignment.Stretch
            ? content
            : control.VerticalAlignment;

    private static void InRow(StringBuilder style, Control control, ParentKind parent)
    {
        style.Append(SelfAlignment.Vertical(control) is { } align ? $"align-self:{align};" : SelfAlignment.Capped(control));

        if (parent == ParentKind.Row && control is global::Avalonia.Controls.Presenters.ContentPresenter { Child: Control { Width: not double.NaN } })
        {
            style.Append("flex:0 0 auto;");
        }
        else if (parent == ParentKind.Row && !double.IsNaN(control.Width))
        {
            style.Append("flex-shrink:0;");
        }
    }

    /// <summary>
    /// Whether a child of a panel that overlaps its children has siblings, so it paints in its own layer, in the order of
    /// the children as Avalonia draws them: what it positions inside (a sticky pane, a raised item) stays under the
    /// children after it, as a scrim after the shell covers the shell's pane. An item of an items panel may have siblings
    /// for another model, so it always paints in its own layer and the plan writes every item alike.
    /// </summary>
    private static bool Overlapped(Control control) => control.GetVisualParent() is Panel { Children.Count: > 1 } or Panel { IsItemsHost: true };
}

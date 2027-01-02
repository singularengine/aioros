using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Diagnostics;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Templates;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// Which panels of a write lift their children (<see cref="Lifts"/>), each answered once for all its children in the
/// write that owns it, as the answer is the panel's (LAYOUT-312).
/// </summary>
internal sealed class LiftedChildren
{
    private readonly Dictionary<Panel, bool> _panels = [];

    /// <summary>
    /// The z-index of a panel's children when one of them has a render transform (one not the identity, set on it, or
    /// one the app's styles set or animate): CSS paints a transformed element over the siblings after it that are not positioned, where Avalonia paints
    /// children in their order, so each child is lifted to the transformed one's layer (0, which a grid's or a flex box's
    /// item takes without <c>position</c>), where the browser paints them in their order too (LAYOUT-104), as it does for an
    /// a canvas that places boxes or an items control whose items one places, whose positioned boxes CSS paints over later
    /// siblings too (MEDIA-27, MEDIA-28); the child that is
    /// or holds the focused element takes 1 there, so no later sibling covers its focus ring (<see cref="BoxStyles.FocusLayer"/>,
    /// LAYOUT-105).
    /// </summary>
    public bool Lifts(Control control) => control.GetVisualParent() is Panel panel and not Canvas && Of(panel);

    private bool Of(Panel panel)
    {
        if (!_panels.TryGetValue(panel, out var lifts))
        {
            lifts = panel.Children.Any(child => child.ZIndex == 0 && (Moves(child) || Panels.CanvasPlacement.Raises(child) || Layered(child) || (Overlaps(panel) && Escapes(child)))) || Panels.SharedCells.Any(panel);
            _panels[panel] = lifts;
        }

        return lifts;
    }

    /// <summary>
    /// Whether the panel's children may overlap, a grid's in their cells and a panel's in its one: what any of them holds
    /// that paints in the layer of positioned elements (<see cref="Escapes"/>) would otherwise paint over the siblings after
    /// it, where Avalonia paints each child, and all it holds, in its own turn.
    /// </summary>
    public static bool Overlaps(Panel panel) => panel is Grid || panel.GetType() == typeof(Panel);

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
}

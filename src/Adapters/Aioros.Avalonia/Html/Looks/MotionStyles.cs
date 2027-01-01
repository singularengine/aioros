using Aioros.Markup;
using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace Aioros.Avalonia.Html.Looks;

internal static partial class MotionStyles
{
    private static readonly FrozenDictionary<string, string> CssProperties = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Height"] = "height",
        ["Width"] = "width",
        ["Opacity"] = "opacity",
        ["Background"] = "background-color",
        ["Foreground"] = "color",
        ["BorderBrush"] = "border-color",
        ["RenderTransform"] = "transform",
        ["StrokeDashOffset"] = "stroke-dashoffset",
        ["BoxShadow"] = "box-shadow",
        ["Effect"] = "filter",
        ["MaxHeight"] = "max-height",
        ["MaxWidth"] = "max-width",
        ["MinHeight"] = "min-height",
        ["MinWidth"] = "min-width",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static HashSet<string> Append(Control control, StringBuilder style, StyleSheet sheet)
    {
        Transitions(control, style);
        var animated = new HashSet<string>(StringComparer.Ordinal);
        if (AnimationsOf(control).Count(MovesMembers) > 1 && control.RenderTransform is Transform)
        {
            animated.Add(Members);
        }

        var moved = GradientMotion.Of(control, AnimationsOf(control));
        var animations = AnimationsOf(control)
            .Select(animation => Animation(animation, sheet, animated, control, moved))
            .ToList();
        Spotlight(control, style, sheet);
        if (Marquee(control, sheet) is { } marquee)
        {
            animations.Add(marquee);
        }

        if (Sweep(control, sheet) is { } sweep)
        {
            style.Append("background-size:200% 100%;background-repeat:repeat-x;");
            animations.Add(sweep);
        }
        if (animations.Count > 0)
        {
            style.Append(CultureInfo.InvariantCulture, $"animation:{string.Join(',', animations)};");
        }

        if (animated.Contains(Members))
        {
            style.Append(CultureInfo.InvariantCulture, $"transform:{MirroredFlows.Transform(TransformMembers.Composed((Transform)control.RenderTransform!, sheet), MirroredFlows.Mirrored(control))};");
        }

        if (animated.Contains("transform") && Entrances.Matrix(control.RenderTransform) is null or { IsIdentity: true } && control.RenderTransformOrigin != RelativePoint.Center)
        {
            style.Append(CultureInfo.InvariantCulture, $"transform-origin:{MirroredFlows.Origin(control.RenderTransformOrigin, MirroredFlows.Mirrored(control))};");
        }

        return animated;
    }

    private static readonly FrozenDictionary<string, string> TransitionProperties = new Dictionary<string, string>(CssProperties, StringComparer.Ordinal)
    {
        ["BorderThickness"] = "border-width",
        ["CornerRadius"] = "border-radius",
        ["Padding"] = "padding",
        ["Margin"] = "margin",
        ["Left"] = "left",
        ["Top"] = "top",
        ["Right"] = "right",
        ["Bottom"] = "bottom",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private static void Transitions(Control control, StringBuilder style)
    {
        var own = Panels.BoxFloors.Following(control, control.Transitions is { Count: > 0 } transitions ? TransitionList(transitions, MirroredFlows.Mirrored(control)) : null);
        var moved = own is not null && own.Split(',').Any(item => item.StartsWith("transform ", StringComparison.Ordinal)) ? null : TransformTransition(control);
        if (string.Join(',', new[] { own, moved }.OfType<string>()) is { Length: > 0 } css)
        {
            style.Append(CultureInfo.InvariantCulture, $"transition:{css};");
        }
    }

    /// <summary>
    /// The transitions listed on the members of the control's render transform (a rotation's angle, a translation's
    /// offset) as one transition of its CSS <c>transform</c>, which the browser interpolates function by function
    /// (MOTION-41): the one that ends last when they differ, as CSS eases the whole transform at once.
    /// </summary>
    private static string? TransformTransition(Control control) =>
        Settled.Parts(control.RenderTransform).SelectMany(part => part.Transitions ?? []).OfType<TransitionBase>()
            .Where(transition => transition.Property is { } property && typeof(Transform).IsAssignableFrom(property.OwnerType))
            .OrderByDescending(transition => transition.Duration + transition.Delay).FirstOrDefault() is { } longest
            ? $"transform {CssValues.Ms(longest.Duration)} {CssValues.Ease(longest.Easing)} {CssValues.Ms(longest.Delay)}"
            : null;

    /// <summary>Avalonia transitions as the value of a CSS <c>transition</c>, one per property the web animates, a canvas side swapped where the control's space is mirrored; null when none is.</summary>
    public static string? TransitionList(IEnumerable<ITransition> transitions, bool mirrored = false)
    {
        var css = string.Join(',', transitions.OfType<TransitionBase>()
            .Where(transition => transition.Property is not null && TransitionProperties.ContainsKey(transition.Property.Name))
            .Select(transition => $"{MirroredFlows.Side(TransitionProperties[transition.Property!.Name], mirrored)} {CssValues.Ms(transition.Duration)} {CssValues.Ease(transition.Easing)} {CssValues.Ms(transition.Delay)}")
            .Distinct(StringComparer.Ordinal));
        return css.Length > 0 ? css : null;
    }

    /// <summary>
    /// The sweep of a text's gradient foreground (MOTION-26): one whole gradient, drawn twice as wide as the text, to the
    /// right every <see cref="Web.SweepProperty"/> seconds, without end; none for a solid foreground.
    /// </summary>
    private static string? Sweep(Control control, StyleSheet sheet)
    {
        if (Web.GetSweep(control) is not (> 0 and var seconds) || control is not TextBlock { Foreground: IGradientBrush })
        {
            return null;
        }

        const string Frames = "0%{background-position:0 0;}100%{background-position:-200% 0;}";
        var name = "a" + CssValues.Hash(Frames);
        sheet.AddRule(name, $"@keyframes {name}{{{Frames}}}\n");
        return $"{name} {CssValues.Ms(TimeSpan.FromSeconds(seconds))} linear 0ms infinite normal none";
    }

    /// <summary>A spotlight's color in the control's class and, once per page, the glow drawn from it under the pointer (MOTION-31).</summary>
    private static void Spotlight(Control control, StringBuilder style, StyleSheet sheet)
    {
        if (CssValues.Brush(Web.GetSpotlight(control)) is not { } color)
        {
            return;
        }

        style.Append(CultureInfo.InvariantCulture, $"--aioros-spotlight:{color};");
        sheet.AddRule("spotlight", "[data-aioros-spotlight]{position:relative}\n[data-aioros-spotlight]::after{content:\"\";position:absolute;inset:0;border-radius:inherit;pointer-events:none;background:radial-gradient(320px circle at var(--x,50%) var(--y,50%),var(--aioros-spotlight),transparent 70%);opacity:0;transition:opacity 300ms}\n[data-aioros-spotlight]:hover::after{opacity:1}\n");
    }

    /// <summary>A marquee's loop (MOTION-30): left by half its width every <see cref="Web.MarqueeProperty"/> seconds, without end, paused under the pointer.</summary>
    private static string? Marquee(Control control, StyleSheet sheet)
    {
        if (Web.GetMarquee(control) is not (> 0 and var seconds))
        {
            return null;
        }

        const string Frames = "0%{transform:translateX(0);}100%{transform:translateX(-50%);}";
        var name = "a" + CssValues.Hash(Frames);
        sheet.AddRule(name, $"@keyframes {name}{{{Frames}}}\n[data-aioros-marquee]:hover{{animation-play-state:paused}}\n");
        return $"{name} {CssValues.Ms(TimeSpan.FromSeconds(seconds))} linear 0ms infinite normal none";
    }

    /// <summary>Whether a key frame of the control's style animations sets the property, so the browser's animation, not a value of the element, draws it.</summary>
    public static bool Animates(Control control, AvaloniaProperty property) =>
        AnimationsOf(control).SelectMany(animation => animation.Children).SelectMany(frame => frame.Setters.OfType<Setter>()).Any(setter => setter.Property == property);

    /// <summary>The animations of the app's styles that Avalonia runs on the control.</summary>
    public static IEnumerable<Animation> AnimationsOf(Control control) => StylesFor(control).SelectMany(item => item.Animations.OfType<Animation>());

    private static string Animation(Animation animation, StyleSheet sheet, HashSet<string> animated, Control control, GradientMotion.Moved? moved)
    {
        var frames = new StringBuilder();
        var ordered = animation.Children.OrderBy(child => child.Cue.CueValue).ToList();
        for (var index = 0; index < ordered.Count; index++)
        {
            var spline = index + 1 < ordered.Count ? Spline(ordered[index + 1]) : string.Empty;
            frames.Append(CultureInfo.InvariantCulture, $"{CssValues.Num(ordered[index].Cue.CueValue * 100)}%{{{Declarations(ordered[index], animated, control, moved)}{spline}}}");
        }

        var name = "a" + CssValues.Hash(frames.ToString());
        sheet.AddRule(name, $"@keyframes {name}{{{frames}}}\n");
        var iterations = animation.IterationCount.IsInfinite ? "infinite" : animation.IterationCount.Value.ToString(CultureInfo.InvariantCulture);
        return $"{name} {CssValues.Ms(animation.Duration)} {CssValues.Ease(animation.Easing)} {CssValues.Ms(animation.Delay)} {iterations} {Direction(animation.PlaybackDirection)} {Fill(animation.FillMode)}";
    }

    /// <summary>
    /// The timing of the run into a key frame with a <c>KeySpline</c>, which Avalonia's animator applies to the progress
    /// from the frame before to this one (<c>Animator.Interpolate</c> eases by the later frame's spline, as WPF's spline key
    /// frames do), written in the earlier frame's block, where CSS times the run to the next frame.
    /// </summary>
    private static string Spline(KeyFrame frame) => frame.KeySpline is { } spline
        ? string.Create(CultureInfo.InvariantCulture, $"animation-timing-function:cubic-bezier({CssValues.Num(spline.ControlPointX1)},{CssValues.Num(spline.ControlPointY1)},{CssValues.Num(spline.ControlPointX2)},{CssValues.Num(spline.ControlPointY2)});")
        : string.Empty;

    /// <summary>The sides of a canvas child's place, which a key frame moves as the inset its place is written with (<see cref="Panels.CanvasPlacement"/>).</summary>
    private static readonly AvaloniaProperty[] Sides = [Canvas.LeftProperty, Canvas.TopProperty, Canvas.RightProperty, Canvas.BottomProperty];

    /// <summary>The CSS property a key frame's setter animates: a canvas side as the inset the child's place is written with, mirrored where the canvas is, else the property's own.</summary>
    private static string? FrameProperty(Control control, AvaloniaProperty property) =>
        Array.IndexOf(Sides, property) >= 0 ? Panels.CanvasPlacement.Name(control, property) : CssProperties.GetValueOrDefault(property.Name);

    private static string Declarations(KeyFrame frame, HashSet<string> animated, Control control, GradientMotion.Moved? moved)
    {
        var declarations = new StringBuilder();
        var transforms = new Dictionary<AvaloniaProperty, object?>();
        foreach (var setter in frame.Setters.OfType<Setter>())
        {
            if (setter.Property is { } transformProperty && typeof(Transform).IsAssignableFrom(transformProperty.OwnerType))
            {
                transforms[transformProperty] = setter.Value;
            }
            else if (setter.Value is IGradientBrush gradient)
            {
                declarations.Append(moved is not null && setter.Property == moved.Property ? GradientMotion.Frame(moved, control, gradient) : string.Empty);
            }
            else if (setter.Property is not null && FrameProperty(control, setter.Property) is { } property)
            {
                animated.Add(property);
                declarations.Append(CultureInfo.InvariantCulture, $"{property}:{FrameValue(property, setter.Value, control)};");
                declarations.Append(Panels.BoxFloors.Frame(control, property, setter.Value));
            }
        }

        if (transforms.Count > 0 && control.RenderTransform is Transform rendered)
        {
            animated.Add("transform");
            declarations.Append(animated.Contains(Members) ? TransformMembers.Frame(rendered, transforms) : string.Create(CultureInfo.InvariantCulture, $"transform:{MirroredFlows.Transform(FrameTransform(rendered, transforms), MirroredFlows.Mirrored(control))};"));
        }

        return declarations.ToString();
    }

    /// <summary>
    /// A key frame's value as CSS: brushes, transforms and sizes as the element writes them, a shape's dash offset in
    /// pixels of its stroke (MOTION-43), a shadow list (MOTION-44) and an effect as its filter (MOTION-45).
    /// </summary>
    private static string? FrameValue(string property, object? value, Control control) => value switch
    {
        IBrush brush => CssValues.Brush(brush),
        ITransform transform => MirroredFlows.Transform(CssValues.Transform(transform), MirroredFlows.Mirrored(control)),
        BoxShadows shadows => shadows.Count == 0 ? "none" : BoxStyles.Shadow(shadows),
        IEffect effect => EffectStyles.Filter(effect) ?? "none",
        null when property == "filter" => "none",
        double offset when property == "stroke-dashoffset" => CssValues.Px(offset * (control is global::Avalonia.Controls.Shapes.Shape shape ? shape.StrokeThickness : 1)),
        double length when property.EndsWith("width", StringComparison.Ordinal) || property.EndsWith("height", StringComparison.Ordinal) || property is "left" or "top" or "right" or "bottom" => CssValues.Px(length),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture),
    };

    private static string FrameTransform(Transform transform, Dictionary<AvaloniaProperty, object?> frame)
    {
        double Value(AvaloniaObject owner, AvaloniaProperty property) =>
            frame.TryGetValue(property, out var value) ? Convert.ToDouble(value, CultureInfo.InvariantCulture) : Convert.ToDouble(SettledValues.Of(owner, property), CultureInfo.InvariantCulture);
        IEnumerable<Transform> parts = transform is TransformGroup group ? group.Children : [transform];
        return string.Join(' ', parts.Select(part => part switch
        {
            TranslateTransform translate => $"translate({CssValues.Px(Value(translate, TranslateTransform.XProperty))},{CssValues.Px(Value(translate, TranslateTransform.YProperty))})",
            ScaleTransform scale => $"scale({CssValues.Num(Value(scale, ScaleTransform.ScaleXProperty))},{CssValues.Num(Value(scale, ScaleTransform.ScaleYProperty))})",
            RotateTransform rotate => $"rotate({CssValues.Num(Value(rotate, RotateTransform.AngleProperty))}deg)",
            SkewTransform skew => $"skew({CssValues.Num(Value(skew, SkewTransform.AngleXProperty))}deg,{CssValues.Num(Value(skew, SkewTransform.AngleYProperty))}deg)",
            _ => CssValues.Matrix(part.Value),
        }));
    }

    /// <summary>The mark, among the animated properties, of a control whose transform's members several animations move, each as its own custom property (<see cref="TransformMembers"/>).</summary>
    public const string Members = "transform-members";

    private static bool MovesMembers(Animation animation) =>
        animation.Children.SelectMany(frame => frame.Setters.OfType<Setter>()).Any(setter => setter.Property is { } property && typeof(Transform).IsAssignableFrom(property.OwnerType));

    public static string Direction(PlaybackDirection direction) => direction switch
    {
        PlaybackDirection.Reverse => "reverse",
        PlaybackDirection.Alternate => "alternate",
        PlaybackDirection.AlternateReverse => "alternate-reverse",
        _ => "normal",
    };

    public static string Fill(FillMode mode) => mode switch
    {
        FillMode.Forward => "forwards",
        FillMode.Backward => "backwards",
        FillMode.Both => "both",
        _ => "none",
    };

    private static IEnumerable<Style> StylesFor(Control control) =>
        Flatten(Sources(control)).OfType<Style>().Where(style => style.Animations.Count > 0 && Matches(style, control));

    /// <summary>
    /// Whether the app's styles, not the control's theme, set or animate its render transform in any of its states (a
    /// tab pill moved by its classes, a card lifted while it is pointed at), or would with a class the model binds on it (a
    /// featured plan's button), so the web may paint it transformed, the same for every item of a list.
    /// </summary>
    public static bool Transforms(Control control) =>
        Nested(Flatten(Sources(control)).OfType<Style>()).Any(style => Moves(style) && style.Selector?.ToString() is { } selector && SelectorText.Matches(States().Replace(selector, string.Empty), control, bound: true));

    /// <summary>
    /// Whether one of the app's styles shows the control in any of its states, or would with a class the model binds on it,
    /// so a control that another style hides lifts its siblings as a shown one does, the same for every item of a list.
    /// </summary>
    public static bool Shows(Control control) =>
        Nested(Flatten(Sources(control)).OfType<Style>()).Any(style => style.Setters.OfType<Setter>().Any(static setter => setter.Property == Visual.IsVisibleProperty && setter.Value is true)
            && style.Selector?.ToString() is { } selector && SelectorText.Matches(States().Replace(selector, string.Empty), control, bound: true));

    /// <summary>
    /// Whether one of the app's styles gives the control an effect or an opacity mask in any of its states, or would with a
    /// class the model binds on it (a handoff's glowing dot), so it is layered the same for every item of a list.
    /// </summary>
    public static bool Layers(Control control) =>
        Nested(Flatten(Sources(control)).OfType<Style>()).Any(style => style.Setters.OfType<Setter>().Any(static setter => (setter.Property == Visual.EffectProperty || setter.Property == Visual.OpacityMaskProperty) && setter.Value is not null)
            && style.Selector?.ToString() is { } selector && SelectorText.Matches(States().Replace(selector, string.Empty), control, bound: true));

    private static bool Moves(Style style) =>
        style.Setters.OfType<Setter>().Any(setter => setter.Property == Visual.RenderTransformProperty)
        || style.Animations.OfType<Animation>().SelectMany(animation => animation.Children).SelectMany(frame => frame.Setters.OfType<Setter>())
            .Any(setter => setter.Property is { } property && (property == Visual.RenderTransformProperty || typeof(Transform).IsAssignableFrom(property.OwnerType)));

    private static IEnumerable<Style> Nested(IEnumerable<Style> styles) =>
        styles.SelectMany(style => Nested(style.Children.OfType<Style>()).Prepend(style));

    private static List<IStyle> Sources(Control control)
    {
        var sources = new List<IStyle>();
        for (StyledElement? element = control; element is not null; element = element.Parent as StyledElement)
        {
            sources.AddRange(element.Styles);
        }

        if (Application.Current is { } application)
        {
            sources.AddRange(application.Styles);
        }

        return sources;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@":(?!not\(|nth-|is\()[a-z-]+(?!\()")]
    private static partial System.Text.RegularExpressions.Regex States();

    private static IEnumerable<IStyle> Flatten(IEnumerable<IStyle> styles) =>
        styles.SelectMany(style => style is Styles nested ? Flatten(nested) : [style]);

    /// <summary>Whether Avalonia applies the style to the control, its selector matched as Avalonia matches it (MOTION-20).</summary>
    private static bool Matches(Style style, Control control) =>
        style.Selector?.ToString() is { } selector && SelectorText.Matches(selector, control);
}

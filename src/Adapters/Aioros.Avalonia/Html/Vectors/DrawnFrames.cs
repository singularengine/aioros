using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Styling;

namespace Aioros.Avalonia.Html.Vectors;

/// <summary>
/// A self-drawn control whose style animates a number its <c>Render</c> draws with (activity rings swept in from
/// nothing), which Avalonia renders again on each frame: the browser cannot run the render, so the drawing is recorded
/// at frames of the animation, its eased progress interpolated between its key frames as Avalonia's animator does, and
/// the frames are shown one after another on the animation's timing (its duration, delay, repeats, direction and fill),
/// the drawing at rest shown when no frame is. An animation of a value that is not a number, or one too long to record,
/// is drawn at rest and reported.
/// </summary>
internal static class DrawnFrames
{
    private const int FramesPerSecond = 24;

    private const int MostFrames = 36;

    public static IReadOnlyList<Animation> Of(Control control) =>
        [.. MotionStyles.AnimationsOf(control).Where(animation => Setters(animation).Any(setter => Drawn(control, setter.Property)))];

    public static bool Write(HtmlContext context, Control control, string attributes, string classes)
    {
        var animations = Of(control);
        if (animations.Count == 0)
        {
            return false;
        }

        if (animations.Count > 1 || Setters(animations[0]).Any(setter => setter.Value is not double))
        {
            context.Plan.Warn($"{control.GetType().Name} draws a value its styles animate other than one number, so the web draws it at rest");
            return false;
        }

        var animation = animations[0];
        var count = Math.Clamp((int)Math.Round(animation.Duration.TotalSeconds * FramesPerSecond), 2, MostFrames);
        var frames = new List<string>();
        foreach (var index in Enumerable.Range(0, count))
        {
            var held = Values(animation, (double)index / (count - 1)).Select(value => control.SetValue(value.Property, value.Value, BindingPriority.Animation)).ToList();
            try
            {
                frames.Add(Drawings.Svg(control, attributes) ?? string.Empty);
            }
            finally
            {
                held.ForEach(release => release?.Dispose());
            }
        }

        var rest = Drawings.Svg(control, attributes);
        if (rest is null || frames.Any(frame => frame.Length == 0))
        {
            return false;
        }

        var timing = $"{CssValues.Ms(animation.Duration)} linear {CssValues.Ms(animation.Delay)} {(animation.IterationCount.IsInfinite ? "infinite" : animation.IterationCount.Value.ToString(CultureInfo.InvariantCulture))} {MotionStyles.Direction(animation.PlaybackDirection)} {MotionStyles.Fill(animation.FillMode)}";
        context.Sheet.AddRule("dfr", ".dfr{display:inline-grid}.dfr>svg{grid-area:1/1}.dfr>svg.dff{opacity:0;animation-timing-function:step-end}\n");
        var html = new StringBuilder($"<span class=\"dfr {classes}\">");
        html.Append(Framed(context, rest, "dfrest", "0%{opacity:0}100%{opacity:0}", timing, frame: false));
        for (var index = 0; index < count; index++)
        {
            var (from, to) = (CssValues.Num(100.0 * index / count), CssValues.Num(100.0 * (index + 1) / count));
            var steps = index == 0 ? $"0%{{opacity:1}}{to}%{{opacity:0}}100%{{opacity:0}}"
                : index == count - 1 ? $"0%{{opacity:0}}{from}%{{opacity:1}}100%{{opacity:1}}"
                : $"0%{{opacity:0}}{from}%{{opacity:1}}{to}%{{opacity:0}}100%{{opacity:0}}";
            html.Append(Framed(context, frames[index], "df" + CssValues.Hash(steps), steps, timing, frame: true));
        }

        context.Plan.Literal(html.Append("</span>").ToString());
        return true;
    }

    private static string Framed(HtmlContext context, string svg, string name, string keyframes, string timing, bool frame)
    {
        var rule = "da" + CssValues.Hash(name + timing);
        context.Sheet.AddRule(name, $"@keyframes {name}{{{keyframes}}}\n");
        context.Sheet.AddRule(rule, $".{rule}{{animation:{name} {timing}{(frame ? string.Empty : ";animation-timing-function:step-end")}}}\n");
        var at = svg.IndexOf(" class=\"", StringComparison.Ordinal);
        var own = (frame ? "dff " : string.Empty) + rule;
        return at < 0 ? svg.Insert(4, $" class=\"{own}\"") : svg.Remove(at, svg.IndexOf('"', at + 8) - at + 1).Insert(at, $" class=\"{own}\"");
    }

    /// <summary>The transitions of numbers the control draws with, which Avalonia eases on the desktop while the web shows the new value at once.</summary>
    public static IEnumerable<string> Eased(Control control) =>
        (control.Transitions ?? []).OfType<TransitionBase>().Select(transition => transition.Property).Where(property => Drawn(control, property)).Select(property => property!.Name);

    private static IEnumerable<Setter> Setters(Animation animation) => animation.Children.SelectMany(frame => frame.Setters.OfType<Setter>());

    private static bool Drawn(Control control, AvaloniaProperty? property) =>
        property is not null && property.OwnerType.IsInstanceOfType(control) && property.OwnerType.Assembly != typeof(Control).Assembly && Drawings.IsSelfDrawn(control);

    /// <summary>The values of the animated numbers at a time of one run, the easing applied to the time and the key frames on each side interpolated, as Avalonia's animator does.</summary>
    private static IEnumerable<(AvaloniaProperty Property, double Value)> Values(Animation animation, double time)
    {
        var eased = animation.Easing.Ease(time);
        var frames = animation.Children.OrderBy(frame => frame.Cue.CueValue).ToList();
        foreach (var property in Setters(animation).Select(setter => setter.Property!).Distinct())
        {
            var stops = frames.SelectMany(frame => frame.Setters.OfType<Setter>().Where(setter => setter.Property == property).Select(setter => (Cue: frame.Cue.CueValue, Value: (double)setter.Value!))).ToList();
            var before = stops.LastOrDefault(stop => stop.Cue <= eased, stops[0]);
            var after = stops.FirstOrDefault(stop => stop.Cue >= eased, stops[^1]);
            var span = after.Cue - before.Cue;
            yield return (property, span <= 0 ? before.Value : before.Value + ((after.Value - before.Value) * (eased - before.Cue) / span));
        }
    }
}

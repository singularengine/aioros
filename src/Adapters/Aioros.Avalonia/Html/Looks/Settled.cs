using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>Changes a control with its transitions held, so each value lands at once as it does on a first render.</summary>
internal static class Settled
{
    /// <summary>
    /// Settles a control whose tree a change rebuilt: the jobs Avalonia posted run, what they built is styled and templated,
    /// and the layout runs again, so the new parts are what Avalonia shows.
    /// </summary>
    public static void Rebuilt(Control control)
    {
        Change(control, static () => { });
        Dispatcher.UIThread.RunJobs();
        ThemeLooks.ExpandTemplates(control);
        Change(control, static () => { });
    }

    public static void Change(Control control, Action change)
    {
        var held = control.GetVisualDescendants().Prepend(control).OfType<Animatable>()
            .Where(visual => visual.Transitions is not null)
            .Select(visual => visual.SetValue(Animatable.TransitionsProperty, null, BindingPriority.Animation))
            .ToList();
        change();
        TopLevel.GetTopLevel(control)?.UpdateLayout();
        held.ForEach(lease => lease?.Dispose());
    }

    /// <summary>
    /// Lands the transitions running on the render transforms of a visual and its descendants (a rotation's bound angle
    /// easing to the model's value): a transform is no visual, so it runs on Avalonia's global clock and starts its
    /// transitions as soon as its binding first sets a value, the window's clocks never reach it, and the binding stays hidden
    /// under the transition's value while it runs; holding its transitions and giving them back ends the running ones and
    /// keeps them for later changes.
    /// </summary>
    public static void Transforms(Visual root)
    {
        foreach (var transform in root.GetSelfAndVisualDescendants().SelectMany(visual => Parts(visual.RenderTransform)).Where(transform => transform.Transitions is { Count: > 0 }).ToList())
        {
            transform.SetValue(Animatable.TransitionsProperty, null, BindingPriority.Animation)?.Dispose();
        }
    }

    /// <summary>A transform and, for a group, every transform in it.</summary>
    public static IEnumerable<Transform> Parts(ITransform? transform) => transform switch
    {
        TransformGroup group => group.Children.SelectMany(Parts).Prepend(group),
        Transform single => [single],
        _ => [],
    };
}

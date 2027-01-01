using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Variants;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// A panel of the app's or a library's that places its children in its own <c>ArrangeOverride</c> (a masonry board),
/// which CSS cannot run: written as a positioned box as tall as Avalonia arranges it at the page's size, each child
/// placed absolutely at the rectangle Avalonia arranged it in, as a <see cref="Canvas"/> places its children. Its items
/// in a bound list are placed by the panel's code for the items each render holds, which the plan cannot lay out, so
/// such a page is answered by the engine.
/// </summary>
internal static class ArrangedPanels
{
    private static ImmutableDictionary<Type, bool> _arranges = ImmutableDictionary<Type, bool>.Empty;

    public static bool ByCode(Panel panel) =>
        ImmutableInterlocked.GetOrAdd(ref _arranges, panel.GetType(), static type =>
            type.Assembly != typeof(Panel).Assembly
            && type.GetRuntimeMethods().Any(static method => method is { Name: "ArrangeOverride", IsStatic: false } && method.DeclaringType?.Assembly != typeof(Panel).Assembly));

    /// <summary>The panel's box at the size Avalonia arranges it in: positioned, held to its size (LAYOUT-268), and its width where it has no stretch to take.</summary>
    public static void Layout(Panel panel, StringBuilder style)
    {
        LaidOut(panel);
        var height = CssValues.Px(panel.Bounds.Height);
        style.Append(CultureInfo.InvariantCulture, $"position:relative;isolation:isolate;height:{height};min-height:{height};min-width:{CssValues.Px(panel.Bounds.Width)};");
        style.Append(!double.IsNaN(panel.Width) || panel.HorizontalAlignment == global::Avalonia.Layout.HorizontalAlignment.Stretch ? string.Empty : $"width:{CssValues.Px(panel.Bounds.Width)};");
    }

    /// <summary>Why the plan cannot write the panel, when its children are the items of a bound list.</summary>
    public static string? Unplanned(Panel panel) =>
        panel.GetVisualParent() is ItemsPresenter { TemplatedParent: ItemsControl items } && (LocalBindings.IsBound(items, ItemsControl.ItemsSourceProperty) || LibraryValues.InBoundList(items))
            ? $"{panel.GetType().Name} places the items of a bound list in its ArrangeOverride, which the plan cannot run for each render's items"
            : null;

    /// <summary>The warning for a panel without a width of its own, whose places the browser keeps at the width the page was laid out at.</summary>
    public static string? Reflows(Panel panel) =>
        double.IsNaN(panel.Width)
            ? $"{panel.GetType().Name} arranges its children in its ArrangeOverride, which the browser cannot run, so the web places them where Avalonia arranges them at the page's size ({CssValues.Px(panel.Bounds.Width)} wide) and they do not follow another width"
            : null;

    /// <summary>A child's place: absolutely at the rectangle Avalonia arranged it in, its margin outside it, from the right edge where the panel's space is mirrored (<see cref="MirroredFlows"/>).</summary>
    public static string Of(Control child)
    {
        var bounds = child.Bounds;
        var margin = child.Margin;
        return string.Create(CultureInfo.InvariantCulture, $"position:absolute;{MirroredFlows.Side("left", MirroredFlows.Mirrored(child))}:{CssValues.Px(bounds.X - margin.Left)};top:{CssValues.Px(bounds.Y - margin.Top)};width:{CssValues.Px(bounds.Width)};height:{CssValues.Px(bounds.Height)};");
    }

    /// <summary>Lays the window out once when the control was not arranged yet, so its children's bounds are where Avalonia places them at the page's size.</summary>
    public static void LaidOut(Control panel)
    {
        if (!panel.IsArrangeValid && TopLevel.GetTopLevel(panel) is Window window)
        {
            Hosting.Realization.Measure(window);
        }
    }
}

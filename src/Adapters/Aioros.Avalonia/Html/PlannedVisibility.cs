using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Templating;
using Aioros.Avalonia.Html.Variants;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;

namespace Aioros.Avalonia.Html;

/// <summary>
/// What a plan records around a control before it is written: the bindings it cannot follow, which fail the plan; the
/// expansions it learns (<see cref="PlanExpansions"/>); and a bound visibility, as a condition around the control, which
/// a control hidden in the compiled model is written shown and laid out for (a list's first item hiding what later ones
/// show, as a select only for unassigned rows), so its look is the one it has when it shows.
/// </summary>
internal sealed class PlannedVisibility(HtmlContext context, Action<Control, ParentKind> writeVisible)
{
    private static readonly AvaloniaProperty[] Unplannable =
    [
        ContentControl.ContentProperty, Layoutable.MaxWidthProperty,
        TextElement.ForegroundProperty,
        Border.BackgroundProperty, Panel.BackgroundProperty,
    ];

    private readonly HashSet<(Control, AvaloniaProperty)> _expanding = [];

    private PlanRecorder Plan => context.Plan;

    /// <summary>
    /// The case the plan's expansions around the control write it for: each expanded property with the value it is
    /// written with, so the writes of one control for one value are told from its writes for another (LAYOUT-263).
    /// </summary>
    public string Case() =>
        string.Join('|', _expanding.Select(static entry => $"{entry.Item2.Name}={Valued(entry.Item1.GetValue(entry.Item2))}").Order(StringComparer.Ordinal));

    private static string Valued(object? value) => value switch
    {
        null => string.Empty,
        string text => text,
        global::Avalonia.Media.ISolidColorBrush brush => brush.Color.ToString(),
        IFormattable formattable => formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
        _ => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value).ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>Writes the control as the plan records it, or false when it is written as any control is.</summary>
    public bool Write(Control control, ParentKind parent)
    {
        if (control.IsVisible || LocalBindings.HasBinding(control, Visual.IsVisibleProperty))
        {
            CheckPlannable(control);
        }

        if (PlanExpansions.Write(Plan, control, _expanding, () => context.Write(control, parent)))
        {
            return true;
        }

        if (Plan.BoundFlag(control, Visual.IsVisibleProperty) is not { } visible)
        {
            return false;
        }

        Plan.Begin(Plan.Scope);
        if (control.IsVisible)
        {
            writeVisible(control, parent);
        }
        else
        {
            using (LocalBindings.Override(control, Visual.IsVisibleProperty, true))
            {
                Settled.Change(control, static () => { });
                writeVisible(control, parent);
            }

            Settled.Change(control, static () => { });
        }

        Plan.Add(new ConditionNode(visible.Getter, Plan.End()) { Source = visible.Spec });
        return true;
    }

    private void CheckPlannable(Control control)
    {
        if (control.TemplatedParent is not null)
        {
            return;
        }

        if (BindingLimits.Unreproducible(control) is { } reason)
        {
            Plan.Fail(reason);
        }

        foreach (var property in Unplannable.Where(property => Plan.ReadsModel(control, property) && !BoundStyles.Paints(control, property) && !ContentTexts.Followed(control, property) && !LibraryValues.MayLearn(control, property) && !TemplateBindings.ShownByTemplate(control, property)))
        {
            Plan.Fail($"{control.GetType().Name}.{property.Name} is bound");
        }
    }
}

using System.Collections.Immutable;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Variants;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;

namespace Aioros.Avalonia.Html.Templating;

/// <summary>
/// A presenter in a library control's template that shows a bound text of its control unchanged
/// (<c>Content="{TemplateBinding Content}"</c>, Aioros.Cosmo's <c>Badge</c>): Avalonia builds a text block for a text and
/// nothing for a null, so the presenter is written for both, the text traced with a text set above the binding when the
/// compiled model holds a null, and each render picks the case of its value.
/// </summary>
internal static class PresentedTexts
{
    private const string Stand = "\u2060";

    /// <summary>The control and the bound property the presenter shows as text, with the path of its binding, or nothing when it shows something else.</summary>
    public static (Control Owner, AvaloniaProperty Property, string Path)? Shown(PlanRecorder plan, ContentPresenter presenter)
    {
        if (presenter.ContentTemplate is not null || presenter.TemplatedParent is not Control parent || !LibraryValues.FromLibrary(parent.GetType())
            || ControlWriters.For(parent) is not null || TemplateBindings.Bound(presenter, ContentPresenter.ContentProperty) is not { } shown
            || !ReferenceEquals(shown.Parent, parent) || parent.GetValue(shown.Property) is not (null or string)
            || LocalBindings.Of(parent, shown.Property) is not { } binding || BindingFormats.Converter(binding) is not null || BindingFormats.TargetNullValue(binding) is not null
            || plan.BoundPath(parent, shown.Property) is not { } path)
        {
            return null;
        }

        return (parent, shown.Property, path);
    }

    public static void Write(PlanRecorder plan, ContentPresenter presenter, (Control Owner, AvaloniaProperty Property, string Path) shown, Action write)
    {
        var compiled = shown.Owner.GetValue(shown.Property);
        var set = new SlotSpec("test", shown.Path, "set");
        var unset = set with { Argument = "null" };
        plan.Add(new ConditionNode(Slots.Getter(set), compiled is null ? Probed(plan, presenter, shown, Stand, write) : Traced(plan, write)) { Source = set });
        plan.Add(new ConditionNode(Slots.Getter(unset), compiled is null ? Traced(plan, write) : Probed(plan, presenter, shown, null, write)) { Source = unset });
    }

    private static ImmutableArray<IPlanNode> Traced(PlanRecorder plan, Action write)
    {
        plan.Begin(plan.Scope);
        write();
        return plan.End();
    }

    private static ImmutableArray<IPlanNode> Probed(PlanRecorder plan, ContentPresenter presenter, (Control Owner, AvaloniaProperty Property, string Path) shown, object? value, Action write)
    {
        ImmutableArray<IPlanNode> body;
        using (LocalBindings.Probe(shown.Owner, shown.Property, value))
        {
            Settled.Rebuilt(presenter);
            body = Traced(plan, write);
        }

        Settled.Rebuilt(presenter);
        return body;
    }
}

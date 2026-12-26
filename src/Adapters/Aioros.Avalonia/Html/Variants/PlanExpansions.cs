using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Templating;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;

namespace Aioros.Avalonia.Html.Variants;

/// <summary>
/// The ways a plan writes a control more than once, or in another scope, because a binding changes how Avalonia renders
/// it: content an app's template selector picks for, typed content, a library control's text shown or null, a bound data context, data triggers of Avalonia's XAML behaviors, bound classes, bound values with a few possibilities, a bound tag that selectors read, enabled states, hit test states and a library control's own values.
/// Each writes the control through <c>write</c> with the binding's value set, and the plan picks a case on each render.
/// </summary>
internal static class PlanExpansions
{
    public static bool Write(PlanRecorder plan, Control control, HashSet<(Control, AvaloniaProperty)> expanding, Action write)
    {
        if (control is ContentPresenter presenter && !expanding.Contains((control, ContentPresenter.ContentProperty)) && Presented(plan, presenter, expanding, write))
        {
            return true;
        }

        if (!expanding.Contains((control, StyledElement.DataContextProperty)) && plan.ContextPath(control) is { } context)
        {
            expanding.Add((control, StyledElement.DataContextProperty));
            plan.Begin(control.DataContext, plan.PathType(context));
            write();
            var source = new SlotSpec("one", context);
            plan.Add(new RepeatNode(Slots.Getter(source), plan.End()) { Source = source });
            expanding.Remove((control, StyledElement.DataContextProperty));
            return true;
        }

        if (BehaviorTriggers.Next(control, expanding) is { } behaviors)
        {
            BehaviorTriggers.WriteVariants(plan, control, behaviors, expanding, write);
            return true;
        }

        if (LearnedValues.Next(control, expanding) is { } learned)
        {
            LearnedValues.WriteVariants(plan, control, learned, expanding, write);
            return true;
        }

        if (BoundClasses.Next(control, expanding) is { } bound)
        {
            BoundClasses.WriteVariants(plan, control, bound, expanding, write);
            return true;
        }

        if (ValueVariants.Next(control, expanding) is { } valued)
        {
            ValueVariants.WriteVariants(plan, control, valued, expanding, write);
            return true;
        }

        if (SelectedTags.Next(control, expanding))
        {
            SelectedTags.WriteVariants(plan, control, expanding, write);
            return true;
        }

        if (EnabledStates.Varies(control, expanding))
        {
            EnabledStates.WriteVariants(plan, control, expanding, write);
            return true;
        }

        if (HitTestStates.Varies(control, expanding))
        {
            HitTestStates.WriteVariants(plan, control, expanding, write);
            return true;
        }

        if (DrawnValues.Next(control, expanding) is { Length: > 0 } drawn)
        {
            DrawnValues.Write(plan, control, drawn, expanding, write);
            return true;
        }

        if (LibraryValues.Candidates(control, expanding) is { Length: > 0 } library)
        {
            LibraryValues.Write(plan, control, library, expanding, write);
            return true;
        }

        return false;
    }

    private static Action<Action>? Cases(PlanRecorder plan, ContentPresenter presenter)
    {
        if (ChosenContent.Owner(presenter) is { } selecting)
        {
            return inner => ChosenContent.Write(plan, selecting, presenter, inner);
        }

        if (LocatedContent.Owner(presenter) is { } located)
        {
            return inner => LocatedContent.Write(plan, located, _ => inner());
        }

        if (TypedContent.Owner(presenter) is { } owner)
        {
            return inner => TypedContent.Write(plan, owner, presenter, inner);
        }

        if (TemplatedContents.Path(plan, presenter) is { } path)
        {
            return inner => TemplatedContents.Write(plan, presenter, path, inner);
        }

        return PresentedTexts.Shown(plan, presenter) is { } shown ? inner => PresentedTexts.Write(plan, presenter, shown, inner) : null;
    }

    /// <summary>A presenter whose content the plan writes in cases: content a template selector picks, typed content, a templated control's value with its data template, or its text.</summary>
    private static bool Presented(PlanRecorder plan, ContentPresenter presenter, HashSet<(Control, AvaloniaProperty)> expanding, Action write)
    {
        var cases = Cases(plan, presenter);
        if (cases is null)
        {
            return false;
        }

        expanding.Add((presenter, ContentPresenter.ContentProperty));
        cases(write);
        expanding.Remove((presenter, ContentPresenter.ContentProperty));
        return true;
    }
}

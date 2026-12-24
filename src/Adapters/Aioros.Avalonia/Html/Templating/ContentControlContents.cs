using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Writers;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;

namespace Aioros.Avalonia.Html.Templating;

/// <summary>
/// A content control's content as its presenter of that name shows it: bound text becomes a slot; a bound value a data
/// template shows is written in the value's scope when the plan follows its path, and, in Avalonia's render, as the
/// template built for it, as a value that is not bound is; anything else is written as it is now.
/// </summary>
internal static class ContentControlContents
{
    /// <summary>Writes the owner's content as the presenter named <paramref name="shown"/> shows it.</summary>
    public static void Write(HtmlContext context, ContentControl owner, string shown, ParentKind parent)
    {
        var plan = context.Plan;
        var built = owner.Content is not (null or string or Control) ? Templated(owner, shown) : null;
        if (owner.Content is not Control && LocalBindings.IsBound(owner, ContentControl.ContentProperty))
        {
            if (built is not null && ItemParts.Presenter(owner, shown) is { } presenter && plan.BoundPath(owner, ContentControl.ContentProperty) is { } path)
            {
                plan.Presented(presenter, ContentPresenter.ContentProperty);
                TemplatedContents.Write(plan, presenter, path, () =>
                {
                    if (presenter.Child is { } child)
                    {
                        context.Write(child, parent);
                    }
                });
                return;
            }

            if (built is null || plan.Planning)
            {
                plan.Value(owner, ContentControl.ContentProperty);
                return;
            }
        }

        if (built is not null)
        {
            plan.WriteConstant(built, () => context.Write(built, parent));
            return;
        }

        context.Content(owner.Content);
    }

    /// <summary>What the owner's presenter built from its content with a data template, when it is more than the content's text.</summary>
    private static Control? Templated(ContentControl owner, string shown)
    {
        ThemeLooks.ExpandTemplates(owner);
        return ItemParts.Presenter(owner, shown) is { Child: { } child } presenter
            && !(child is TextBlock text && string.Equals(text.Text, PlanValues.Format(presenter.Content), StringComparison.Ordinal))
                ? child
                : null;
    }
}

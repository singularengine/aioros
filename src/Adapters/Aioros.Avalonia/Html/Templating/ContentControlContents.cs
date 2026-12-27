using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Writers;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;

namespace Aioros.Avalonia.Html.Templating;

/// <summary>
/// A content control's content as its presenter of that name shows it: bound text becomes a slot; a bound value a data
/// template shows is written in the value's scope when the plan follows its path, once for each typed template when the
/// template is picked by the value's type (<see cref="TypedContent"/>), and, in Avalonia's render, as the template built
/// for it, as a value that is not bound is; anything else is written as it is now.
/// </summary>
internal static class ContentControlContents
{
    /// <summary>Writes the owner's content as the presenter named <paramref name="shown"/> shows it.</summary>
    public static void Write(HtmlContext context, ContentControl owner, string shown, ParentKind parent)
    {
        var plan = context.Plan;
        var built = Builds(owner) ? Templated(owner, shown) : null;
        if (owner.Content is not Control && LocalBindings.IsBound(owner, ContentControl.ContentProperty))
        {
            if (plan.Planning && Picked(context, owner, shown, parent))
            {
                return;
            }

            if (built is not null && ItemParts.Presenter(owner, shown) is { } presenter && plan.BoundPath(owner, ContentControl.ContentProperty) is { } path)
            {
                plan.Presented(presenter, ContentPresenter.ContentProperty);
                TemplatedContents.Write(plan, presenter, path, () => WriteChild(context, presenter, parent));
                return;
            }

            if (built is null || plan.Planning)
            {
                StyledTexts.Write(context, ItemParts.Presenter(owner, shown), () => plan.Value(owner, ContentControl.ContentProperty));
                return;
            }
        }

        if (built is not null)
        {
            plan.WriteConstant(built, () => context.Write(built, parent));
            return;
        }

        StyledTexts.Write(context, ItemParts.Presenter(owner, shown), () => Text(context, owner, shown));
    }

    private static void Text(HtmlContext context, ContentControl owner, string shown)
    {
        if (owner.Content is string text && RecognizesAccessKey(owner, shown))
        {
            context.Plan.Text(TextWriters.StripAccessKey(text).Text);
            return;
        }

        context.Content(owner.Content);
    }

    /// <summary>Writes a bound content whose view its value's type picks (<see cref="LocatedContent"/>, <see cref="TypedContent"/>), or nothing when no view is picked by type.</summary>
    private static bool Picked(HtmlContext context, ContentControl owner, string shown, ParentKind parent)
    {
        if (shown == "PART_ContentPresenter" && LocatedContent.Applies(owner))
        {
            LocatedContent.Write(context.Plan, owner, holding => WriteChild(context, holding, parent));
            return true;
        }

        if (TypedContent.Applies(owner) && ItemParts.Presenter(owner, shown) is { } typed)
        {
            TypedContent.Write(context.Plan, owner, typed, holding => WriteChild(context, holding, parent));
            return true;
        }

        return false;
    }

    /// <summary>Whether the owner's presenter shows its text content as an <c>AccessText</c>, the access key's marker hidden (Fluent's button and check box templates).</summary>
    public static bool RecognizesAccessKey(ContentControl owner, string shown = "PART_ContentPresenter")
    {
        ThemeLooks.ExpandTemplates(owner);
        return ItemParts.Presenter(owner, shown) is { RecognizesAccessKey: true };
    }

    private static void WriteChild(HtmlContext context, ContentPresenter presenter, ParentKind parent)
    {
        if (presenter.Child is { } child)
        {
            context.Write(child, parent);
        }
    }

    /// <summary>Whether a data template may build the content: a value that is not a control, other than text unless the owner's own template shows it.</summary>
    private static bool Builds(ContentControl owner) => owner.Content is not (null or Control) && (owner.Content is not string || owner.ContentTemplate is not null);

    /// <summary>
    /// What the owner's presenter built from its content with a data template, when it is more than the content's text: a
    /// text its own <c>ContentTemplate</c> builds is the template's, styled as it styles it, even for a string content
    /// (Neon's price in a <c>DataTemplate x:DataType="x:String"</c>), where Avalonia's default template only shows the text.
    /// </summary>
    private static Control? Templated(ContentControl owner, string shown)
    {
        ThemeLooks.ExpandTemplates(owner);
        return ItemParts.Presenter(owner, shown) is { Child: { } child } presenter
            && (owner.ContentTemplate is not null || !(child is TextBlock text && string.Equals(text.Text, PlanValues.Format(presenter.Content), StringComparison.Ordinal)))
                ? child
                : null;
    }
}

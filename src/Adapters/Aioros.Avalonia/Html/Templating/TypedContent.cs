using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Markup.Xaml.Templates;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Templating;

/// <summary>
/// A <c>ContentControl</c> whose content is bound to data that takes its <c>DataTemplate</c> by type: the presenter is
/// written once per typed template, each learned from the bound value when it is of that type or from a stand-in, and
/// each render picks the case of the value's type; a content control's null value is written as Avalonia's presenter
/// builds it, with its default template, which no typed template takes (ENGINE-1000). A transitioning control keeps
/// its outgoing content in its other presenter while a null value comes in, so its null value is not planned.
/// </summary>
internal static class TypedContent
{
    public static bool Applies(Control control) =>
        control is ContentControl owner && (owner.GetType() == typeof(ContentControl) || owner.GetType() == typeof(TransitioningContentControl)) && LocalBindings.Of(owner, ContentControl.ContentProperty) is { } binding
        && BindingFormats.StringFormat(binding) is null && owner.Content is not Control && !TemplateSelectors.IsSelector(owner.ContentTemplate) && TypedItems.Templates(owner, owner.ContentTemplate).Any(template => template.DataType is not null);

    public static ContentControl? Owner(Control control) =>
        control is ContentPresenter { TemplatedParent: ContentControl owner } presenter && Shows(owner, presenter) && Applies(owner) ? owner : null;

    /// <summary>Whether the presenter is the one that shows the owner's content: a content control's own, or the one of a transitioning control's two that holds its content now.</summary>
    private static bool Shows(ContentControl owner, ContentPresenter presenter) =>
        presenter.Name == "PART_ContentPresenter" || (owner is TransitioningContentControl && presenter.Name == "PART_ContentPresenter2" && ReferenceEquals(presenter.Content, owner.Content));

    public static void Write(PlanRecorder plan, ContentControl owner, ContentPresenter presenter, Action write) => Write(plan, owner, presenter, _ => write());

    /// <summary>
    /// Writes the content once per typed template, through the presenter that shows each sample: a transitioning content
    /// control moves a new content to its other presenter, so each case is written from the one that holds it.
    /// </summary>
    public static void Write(PlanRecorder plan, ContentControl owner, ContentPresenter presenter, Action<ContentPresenter> write)
    {
        if (plan.BoundPath(owner, ContentControl.ContentProperty) is not { } path)
        {
            return;
        }

        var current = owner.Content;
        var cases = ImmutableArray.CreateBuilder<TypeCase>();
        foreach (var template in TypedItems.Templates(owner, owner.ContentTemplate))
        {
            var type = template.DataType ?? typeof(object);
            if (Sample(current, type) is not { } sample)
            {
                plan.Fail($"a content template for {type.Name} that cannot be learned from a stand-in");
                return;
            }

            using (LocalBindings.Override(owner, ContentControl.ContentProperty, sample))
            {
                TopLevel.GetTopLevel(owner)?.UpdateLayout();
                var shown = Holding(owner, sample) ?? presenter;
                ThemeLooks.ExpandTemplates(shown);
                plan.Begin(shown.DataContext);
                write(shown);
                cases.Add(new TypeCase(type, plan.End()));
            }
        }

        var none = owner is TransitioningContentControl ? default : Null(plan, owner, presenter, write);
        TopLevel.GetTopLevel(owner)?.UpdateLayout();
        ThemeLooks.ExpandTemplates(presenter);
        var source = new SlotSpec("one", path);
        var repeat = new RepeatNode(Slots.Getter(source), [new TypeSwitchNode(cases.ToImmutable())]) { Source = source };
        if (none.IsDefault)
        {
            plan.Add(repeat);
            return;
        }

        var set = new SlotSpec("test", path, "set");
        var unset = set with { Argument = "null" };
        plan.Add(new ConditionNode(Slots.Getter(set), [repeat]) { Source = set });
        plan.Add(new ConditionNode(Slots.Getter(unset), none) { Source = unset });
    }

    /// <summary>What the presenter shows for a null content, in the owner's scope.</summary>
    private static ImmutableArray<IPlanNode> Null(PlanRecorder plan, ContentControl owner, ContentPresenter presenter, Action<ContentPresenter> write)
    {
        using (LocalBindings.Override(owner, ContentControl.ContentProperty, null))
        {
            TopLevel.GetTopLevel(owner)?.UpdateLayout();
            ThemeLooks.ExpandTemplates(presenter);
            plan.Begin(plan.Scope);
            write(presenter);
            return plan.End();
        }
    }

    private static ContentPresenter? Holding(ContentControl owner, object sample) =>
        owner is TransitioningContentControl
            ? owner.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault(candidate => candidate.TemplatedParent == owner && ReferenceEquals(candidate.Content, sample))
            : null;

    private static object? Sample(object? current, Type type) =>
        type.IsInstanceOfType(current) ? current
        : type.IsAbstract || type.IsInterface ? null
        : type == typeof(object) ? new object()
        : RuntimeHelpers.GetUninitializedObject(type);
}

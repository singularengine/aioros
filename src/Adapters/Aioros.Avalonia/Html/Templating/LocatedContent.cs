using System.Collections.Immutable;
using System.Reflection;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Writers;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Templates;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Templating;

/// <summary>
/// A <c>ContentControl</c> whose bound content takes its view from an app's own data template in its hosts' or the
/// application's <c>DataTemplates</c> that is no typed <c>DataTemplate</c>, as the MVVM template's <c>ViewLocator</c>
/// builds a view by its view model's type: the content is written once per type of the values the page's data holds for
/// it (the contents of the page's content controls bound the same way, and the same member on every instance the page
/// shows), each from such a value as Avalonia builds its view, and each render writes the case of exactly its value's
/// type, a value of any other type being a miss the engine answers (<see cref="TypeSwitchNode.Exact"/>).
/// </summary>
internal static class LocatedContent
{
    private const int MostTypes = 32;

    public static bool Applies(Control control) =>
        control is ContentControl owner && (owner.GetType() == typeof(ContentControl) || owner.GetType() == typeof(TransitioningContentControl)) && owner.ContentTemplate is null
        && LocalBindings.Of(owner, ContentControl.ContentProperty) is { } binding && BindingFormats.StringFormat(binding) is null && owner.Content is not Control
        && Locator(owner) is not null;

    public static ContentControl? Owner(Control control) =>
        control is ContentPresenter { TemplatedParent: ContentControl owner } presenter && presenter.Name == "PART_ContentPresenter" && Applies(owner) ? owner : null;

    /// <summary>The app's own data template among the owner's hosts' and the application's, when no typed <c>DataTemplate</c> comes before it in Avalonia's order.</summary>
    private static IDataTemplate? Locator(ContentControl owner)
    {
        var hosts = owner.GetLogicalAncestors().Prepend(owner).OfType<IDataTemplateHost>().Where(host => host.IsDataTemplatesInitialized).SelectMany(host => host.DataTemplates)
            .Concat(Application.Current?.DataTemplates ?? []);
        foreach (var template in hosts)
        {
            if (template is DataTemplate)
            {
                return null;
            }

            if (TemplateSelectors.IsSelector(template))
            {
                return template;
            }
        }

        return null;
    }

    public static void Write(PlanRecorder plan, ContentControl owner, Action<ContentPresenter> write)
    {
        if (plan.BoundPath(owner, ContentControl.ContentProperty) is not { } path)
        {
            return;
        }

        var samples = Held(plan, owner, path).Where(value => value is not null).DistinctBy(value => value!.GetType()).ToList();
        if (samples.Count > MostTypes)
        {
            plan.Fail($"{owner.GetType().Name}.Content is bound to values of more than {MostTypes} types an app's data template builds a view for, which the plan does not learn one by one");
            return;
        }

        var cases = ImmutableArray.CreateBuilder<TypeCase>();
        foreach (var sample in samples)
        {
            cases.Add(new TypeCase(sample!.GetType(), Case(plan, owner, sample, write)));
        }

        var none = Case(plan, owner, null, write);
        Settled.Rebuilt(owner);
        var source = new SlotSpec("one", path);
        plan.Add(new RepeatNode(Slots.Getter(source), [new TypeSwitchNode(cases.ToImmutable()) { Exact = true, None = none }]) { Source = source });
    }

    /// <summary>The content written with this value, as Avalonia builds its view, in the value's scope.</summary>
    private static ImmutableArray<IPlanNode> Case(PlanRecorder plan, ContentControl owner, object? sample, Action<ContentPresenter> write)
    {
        using (LocalBindings.Override(owner, ContentControl.ContentProperty, sample))
        {
            Settled.Rebuilt(owner);
            plan.Begin(sample);
            if (((sample is null ? null : Holding(owner, sample)) ?? ItemParts.Presenter(owner, "PART_ContentPresenter")) is { } shown)
            {
                ThemeLooks.ExpandTemplates(shown);
                write(shown);
            }

            return plan.End();
        }
    }

    /// <summary>
    /// The values the page's data holds for the content: those of the page's content controls of the owner's type bound the
    /// same way (each item of a list), and, for a member's path, that member on every object the page shows that declares
    /// it as the owner's does (Forge's <c>Selected.Settings</c> on each field of its list).
    /// </summary>
    private static IEnumerable<object?> Held(PlanRecorder plan, ContentControl owner, string path)
    {
        yield return owner.Content;
        var description = (LocalBindings.Of(owner, ContentControl.ContentProperty) as IDescription)?.Description;
        var root = (Visual?)TopLevel.GetTopLevel(owner) ?? owner;
        var shown = root.GetVisualDescendants().OfType<Control>().ToList();
        foreach (var other in shown.OfType<ContentControl>().Where(candidate => candidate.GetType() == owner.GetType() && !ReferenceEquals(candidate, owner)))
        {
            if (LocalBindings.Of(other, ContentControl.ContentProperty) is IDescription { Description: var each } && each == description)
            {
                yield return other.Content;
            }
        }

        var dot = path.LastIndexOf('.');
        if (path.Length == 0 || path.Contains('[', StringComparison.Ordinal) || PropertyPaths.Getter(dot < 0 ? string.Empty : path[..dot])(plan.Scope) is not { } holder
            || Declared(holder.GetType(), path[(dot + 1)..]) is not { } member)
        {
            yield break;
        }

        var objects = shown.Select(control => control.DataContext).Concat(shown.OfType<ItemsControl>().SelectMany(items => items.ItemsSource?.Cast<object?>() ?? []));
        foreach (var instance in objects.OfType<object>().Distinct(ReferenceEqualityComparer.Instance))
        {
            if (Declared(instance.GetType(), member.Name) is { } found && found.GetMethod?.GetBaseDefinition().DeclaringType == member.GetMethod?.GetBaseDefinition().DeclaringType)
            {
                yield return found.GetValue(instance);
            }
        }
    }

    private static PropertyInfo? Declared(Type type, string name) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.Name == name && property.GetIndexParameters().Length == 0).MaxBy(property => Depth(property.DeclaringType));

    private static int Depth(Type? type) => type is null ? 0 : 1 + Depth(type.BaseType);

    private static ContentPresenter? Holding(ContentControl owner, object sample) =>
        owner is TransitioningContentControl
            ? owner.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault(candidate => candidate.TemplatedParent == owner && ReferenceEquals(candidate.Content, sample))
            : null;
}

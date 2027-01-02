using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.CompilerServices;
using Aioros.Avalonia.Hosting;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Markup.Xaml.Templates;

namespace Aioros.Avalonia.Html.Templating;

/// <summary>
/// Lets the plan learn the item template of a list that is empty when the page is compiled: one stand-in item of the
/// template's declared data type fills the list above its binding while the template is written, then goes away. The
/// slots come from the bindings' paths, so the stand-in's values never reach a page.
/// </summary>
internal static class StandIns
{
    public static IDisposable? Fill(ItemsControl items) =>
        ((items.ItemTemplate as DataTemplate)?.DataType ?? ItemType(items.ItemsSource?.GetType())) is { } type ? Fill(items, type) : null;

    /// <summary>Fills the list with one stand-in of the given type, or nothing when no stand-in can be made of it.</summary>
    public static IDisposable? Fill(ItemsControl items, Type type) => Make(type) is { } item ? Fill(items, item) : null;

    /// <summary>Fills the list with the given item alone, above its binding, which the plan still reads.</summary>
    public static IDisposable? Fill(ItemsControl items, object item) => Fill(items, [item]);

    /// <summary>
    /// Fills the list with the given items, above its binding, which the plan still reads; a selection bound two way is
    /// held at its value meanwhile, or, as Avalonia keeps a list's selection as a direct property no value can be set
    /// above, the list's data context is held empty, so the stand-ins never clear the model's selection.
    /// </summary>
    public static IDisposable? Fill(ItemsControl items, object?[] list)
    {
        var held = items is SelectingItemsControl selecting ? Selection.Select(property => Hold(selecting, property)).OfType<IDisposable>().ToList() : [];
        var leases = new Leases([Plans.LocalBindings.Override(items, ItemsControl.ItemsSourceProperty, list), .. Enumerable.Reverse(held)]);
        try
        {
            Realization.Realize(items);
            TopLevel.GetTopLevel(items)?.UpdateLayout();
            return leases;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            leases.Dispose();
            throw Unlaid(items, list, error);
        }
    }

    /// <summary>
    /// Why the plan could not learn the list's item template, as its layout or its writing threw while the list held the
    /// given stand-ins: their type, what threw, and where the list is in the page.
    /// </summary>
    public static Plans.PlanCompileException Unlaid(ItemsControl items, IEnumerable<object?> list, Exception error) =>
        new($"the {items.GetType().Name} is empty as the page is compiled, so the plan lays it out with a stand-in {string.Join(", ", list.Select(static item => item?.GetType().Name ?? "null").Distinct(StringComparer.Ordinal))} "
            + $"made of empty values to learn its item template, and that layout threw {Plans.PlanCompileException.Thrown(error)}: a member of the item the template reads may not be null (an empty list or text rather than null), or the list may hold an item when the page is compiled", error)
        {
            At = Plans.SourcePositions.Of(items, []),
        };

    /// <summary>A stand-in of the given type, or nothing when none can be made of it.</summary>
    public static object? Make(Type type)
    {
        if ((type.IsAbstract || type.IsInterface ? Implementation(type) : type) is not { } concrete)
        {
            return null;
        }

        return concrete == typeof(string) ? string.Empty : concrete == typeof(object) ? new object() : WithTexts(Constructed(concrete) ?? RuntimeHelpers.GetUninitializedObject(concrete));
    }

    /// <summary>
    /// The stand-in with its texts empty rather than null and its members of a class type stand-ins too, so a presenter
    /// shows a text where an item shows one (a library control's bound <c>Content</c>, through a path of any length) and
    /// the plan follows it as it does for a list compiled with items.
    /// </summary>
    private static object WithTexts(object item) => WithTexts(item, [item.GetType()]);

    private static object WithTexts(object item, ImmutableHashSet<Type> made)
    {
        foreach (var property in item.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(static property => property.SetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0))
        {
            if (property.PropertyType == typeof(string))
            {
                property.SetValue(item, string.Empty);
            }
            else if (Member(property.PropertyType, made))
            {
                property.SetValue(item, WithTexts(RuntimeHelpers.GetUninitializedObject(property.PropertyType), made.Add(property.PropertyType)));
            }
        }

        return item;
    }

    /// <summary>
    /// The stand-in made by its public constructor of the fewest parameters, each given an empty text, an empty list or
    /// its type's default, so the members the constructor fills (a primary constructor's lists) are empty, not null.
    /// </summary>
    private static object? Constructed(Type type)
    {
        if (type.GetConstructors().OrderBy(static constructor => constructor.GetParameters().Length).FirstOrDefault() is not { } constructor)
        {
            return null;
        }

        var arguments = constructor.GetParameters().Select(static parameter => parameter.ParameterType == typeof(string) ? string.Empty
            : Empty(parameter.ParameterType) ?? (parameter.ParameterType.IsValueType ? RuntimeHelpers.GetUninitializedObject(parameter.ParameterType) : null)).ToArray();
        try
        {
            return constructor.Invoke(arguments);
        }
        catch (TargetInvocationException)
        {
            return null;
        }
    }

    /// <summary>
    /// An empty list of a collection member's type (an array, an immutable array or list, a list or an observable
    /// collection, or an interface a list implements: <c>IList&lt;T&gt;</c>, <c>IReadOnlyList&lt;T&gt;</c>, <c>IEnumerable&lt;T&gt;</c>), so the stand-in's children are no items, as a model's empty list is, rather than a null or default
    /// value its getters and bindings would fail on.
    /// </summary>
    private static object? Empty(Type type)
    {
        if (type.IsArray)
        {
            return Array.CreateInstance(type.GetElementType()!, 0);
        }

        if (!type.IsGenericType || type.GetGenericArguments() is not [var element])
        {
            return null;
        }

        var definition = type.GetGenericTypeDefinition();
        return definition == typeof(ImmutableArray<>) ? typeof(ImmutableArray<>).MakeGenericType(element).GetField(nameof(ImmutableArray<int>.Empty))!.GetValue(null)
            : definition == typeof(ImmutableList<>) ? typeof(ImmutableList<>).MakeGenericType(element).GetField(nameof(ImmutableList<int>.Empty))!.GetValue(null)
            : definition == typeof(List<>) || definition == typeof(System.Collections.ObjectModel.ObservableCollection<>) ? Activator.CreateInstance(type)
            : type.IsInterface && type.IsAssignableFrom(typeof(List<>).MakeGenericType(element)) ? Activator.CreateInstance(typeof(List<>).MakeGenericType(element))
            : null;
    }

    private static bool Member(Type type, ImmutableHashSet<Type> made) =>
        made.Count < Depth && !made.Contains(type)
        && type is { IsClass: true, IsAbstract: false, IsArray: false, ContainsGenericParameters: false }
        && !typeof(System.Collections.IEnumerable).IsAssignableFrom(type) && !typeof(Delegate).IsAssignableFrom(type)
        && Hosting.AssemblyNames.Of(type.Assembly) is { Length: > 0 } name && !name.StartsWith("System", StringComparison.Ordinal) && !name.StartsWith("Avalonia", StringComparison.Ordinal);

    private const int Depth = 3;

    /// <summary>A concrete class of an interface or an abstract class, from the loaded assemblies that can name it, the first by name so a compile is repeatable.</summary>
    private static Type? Implementation(Type type)
    {
        var declaring = type.Assembly.GetName().Name;
        return AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => !assembly.IsDynamic && (assembly == type.Assembly || assembly.GetReferencedAssemblies().Any(reference => reference.Name == declaring)))
            .SelectMany(Types)
            .Where(candidate => candidate is { IsAbstract: false, IsInterface: false, ContainsGenericParameters: false } && type.IsAssignableFrom(candidate))
            .OrderBy(static candidate => candidate.FullName, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static IEnumerable<Type> Types(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException partial)
        {
            return partial.Types.OfType<Type>();
        }
    }

    private static readonly AvaloniaProperty[] Selection =
        [SelectingItemsControl.SelectedItemProperty, SelectingItemsControl.SelectedIndexProperty, SelectingItemsControl.SelectedValueProperty];

    private static IDisposable? Hold(SelectingItemsControl list, AvaloniaProperty property) =>
        BindingOperations.GetBindingExpressionBase(list, property) is { } binding && Plans.BindingModes.WritesToSource(binding)
            ? property.IsDirect ? list.SetValue(StyledElement.DataContextProperty, null, BindingPriority.Animation) : Plans.LocalBindings.Override(list, property, list.GetValue(property))
            : null;

    private sealed class Leases(IReadOnlyList<IDisposable?> leases) : IDisposable
    {
        public void Dispose()
        {
            foreach (var lease in leases)
            {
                lease?.Dispose();
            }
        }
    }

    /// <summary>The type of a list's items, from its <c>IEnumerable&lt;T&gt;</c>, or nothing for a list that does not say.</summary>
    public static Type? ItemType(Type? list) =>
        list?.GetInterfaces().Append(list).FirstOrDefault(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];
}

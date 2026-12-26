using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Data.Core;
using Aioros.Runtime.Slots;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// A <c>MultiBinding</c> in a plan: the values of its bindings, by their paths, through its multi-value converter (a
/// <c>StringFormat</c> is Avalonia's <c>StringFormatMultiValueConverter</c> around the converter), as Avalonia
/// publishes them.
/// </summary>
internal static class MultiBindings
{
    private static ImmutableDictionary<string, IMultiValueConverter> _resolved = ImmutableDictionary<string, IMultiValueConverter>.Empty;

    public static bool Has(AvaloniaObject target, AvaloniaProperty property) =>
        BindingOperations.GetBindingExpressionBase(target, property) is { } expression && expression.GetType().Name == "MultiBindingExpression";

    public static (ValueGetter Getter, SlotSpec? Spec)? Of(PlanRecorder plan, AvaloniaObject target, AvaloniaProperty property)
    {
        if (BindingOperations.GetBindingExpressionBase(target, property) is not { } expression || expression.GetType().Name != "MultiBindingExpression")
        {
            return null;
        }

        if (Constant(expression, target))
        {
            plan.Follow(target, property);
            return null;
        }

        var type = expression.GetType();
        var converter = Member(type, "Converter")?.GetValue(expression) as IMultiValueConverter;
        var parameter = Member(type, "ConverterParameter")?.GetValue(expression);
        var descriptions = Descriptions(expression);
        if (ReadsLayout(plan, target, property, descriptions))
        {
            return null;
        }

        var constants = new List<object?>();
        if (Arguments(plan, target, property, expression, descriptions, constants) is not { } paths)
        {
            return null;
        }

        if (converter is null || paths.Any(path => path is null) || !plan.InScope(target))
        {
            plan.Fail($"{target.GetType().Name}.{property.Name} is bound with a MultiBinding the plan cannot follow");
            return null;
        }

        plan.Follow(target, property);
        var getter = Getter([.. paths.Select(path => path!.StartsWith('=') ? Held(constants[int.Parse(path.AsSpan(1), CultureInfo.InvariantCulture)]) : PropertyPaths.Getter(path))], converter, parameter, property.PropertyType);
        return (getter, Spec(converter, parameter, property, paths, constants));
    }

    /// <summary>The slot the plans file keeps: the paths and constants' places, the converter's reference, its parameter, the target type and the constants; nothing for a converter or a parameter it cannot keep.</summary>
    private static SlotSpec? Spec(IMultiValueConverter converter, object? parameter, AvaloniaProperty property, List<string?> paths, List<object?> constants) =>
        Reference(converter) is not { } reference || parameter is not (null or string)
            ? null
            : new SlotSpec("multi", string.Join('|', paths), reference)
            {
                Values = [parameter as string ?? string.Empty, parameter is null ? "null" : "text", property.PropertyType.AssemblyQualifiedName!, .. constants.SelectMany(static value => MultiArguments.Kept(value) is var (kind, text) ? new[] { kind, text } : [])],
            };

    /// <summary>
    /// The paths the multi-binding's bindings read, with each constant one's place (<see cref="MultiArguments.Constant"/>)
    /// and its value added to <paramref name="constants"/>; nothing, with the plan failed, when a binding reads a source the
    /// plan cannot follow or a constant the plans file cannot keep.
    /// </summary>
    private static List<string?>? Arguments(PlanRecorder plan, AvaloniaObject target, AvaloniaProperty property, BindingExpressionBase expression, List<string?>? descriptions, List<object?> constants)
    {
        var children = BindingSources.Children(expression) ?? [];
        if (children.Any(child => BindingSources.Explicit(child, target, out _) && !BindingSources.IsConstant(child, target)))
        {
            plan.Fail($"{target.GetType().Name}.{property.Name} is bound with a MultiBinding that reads some bindings through Source and others from the data context, which the plan cannot follow");
            return null;
        }

        var paths = descriptions?.Select((description, index) => Static(target, children, index, description, out var value) ? Kept(constants, value) : Path(plan, target, description)).ToList();
        if (constants.FindIndex(static value => MultiArguments.Kept(value) is null) is var unkept and >= 0)
        {
            plan.Fail($"{target.GetType().Name}.{property.Name} is bound with a MultiBinding whose x:Static argument is {constants[unkept]?.GetType().Name ?? "null"}, a constant the plans file cannot keep (only a number, a text or a flag)");
            return null;
        }

        if (paths is null)
        {
            plan.Fail($"{target.GetType().Name}.{property.Name} is bound with a MultiBinding the plan cannot follow");
        }
        else if (paths.FirstOrDefault(path => path is not null && Implicit((target as StyledElement)?.DataContext, path) is not null) is { } hidden)
        {
            plan.Fail($"{target.GetType().Name}.{property.Name} is bound with a MultiBinding that reads {hidden}, a member {Implicit((target as StyledElement)?.DataContext, hidden)} implements only through an interface, which a compiled binding reads through the type it declares and the plan's paths do not");
            return null;
        }

        return paths;
    }

    /// <summary>
    /// Whether the binding at this index reads an explicit source that is app state (an <c>x:Static</c> member), which
    /// Avalonia resolves once, when the binding is created (ENGINE-60), and its value: the source, or the member its path
    /// names on it.
    /// </summary>
    private static bool Static(AvaloniaObject target, ImmutableArray<BindingExpressionBase> children, int index, string? description, out object? value)
    {
        value = null;
        if (index >= children.Length || !BindingSources.Explicit(children[index], target, out var source) || !BindingSources.IsConstant(children[index], target))
        {
            return false;
        }

        value = string.IsNullOrEmpty(description) ? source : PropertyPaths.Getter(description)(source);
        return true;
    }

    /// <summary>
    /// The type along a simple path from the scope that has the next member only as an interface's (Roster's
    /// <c>Squad.Count</c> on the list a collection expression builds for an <c>IReadOnlyList&lt;T&gt;</c>), or nothing.
    /// </summary>
    private static string? Implicit(object? scope, string path)
    {
        if (!ElementBindings.IsSimplePath(path))
        {
            return null;
        }

        foreach (var member in path.TrimStart('!').Split('.'))
        {
            if (scope is null)
            {
                return null;
            }

            var type = scope.GetType();
            if (type.GetProperty(member, BindingFlags.Public | BindingFlags.Instance) is not { } read)
            {
                return type.GetInterfaces().Any(face => face.GetProperty(member) is not null) ? type.Name : null;
            }

            scope = read.GetIndexParameters().Length == 0 ? read.GetValue(scope) : null;
        }

        return null;
    }

    private static string Kept(List<object?> constants, object? value)
    {
        constants.Add(value);
        return MultiArguments.Constant(constants.Count - 1);
    }

    private static ValueGetter Held(object? value) => _ => value;

    /// <summary>
    /// The path a binding of the multi-binding reads in the plan: its own simple path, or for one that reads an ancestor's
    /// data context (<c>$parent[UserControl].((m:Kitchen)DataContext).Servings</c>) the path from the scope that holds it.
    /// </summary>
    private static string? Path(PlanRecorder plan, AvaloniaObject target, string? description) =>
        description is null ? null
        : ElementBindings.IsSimplePath(description) ? description
        : plan.AncestorPath(target, description) is { } path && (ElementBindings.IsSimplePath(path) || path.StartsWith('^')) ? path
        : null;

    /// <summary>The paths of the multi-binding's bindings, as Avalonia describes them; nothing when its expressions are not found.</summary>
    private static List<string?>? Descriptions(BindingExpressionBase expression) =>
        (expression.GetType().GetRuntimeFields().FirstOrDefault(field => field.Name == "_expressions")?.GetValue(expression) as Array)?.Cast<object?>()
            .Select(item => (item as IDescription)?.Description).ToList();

    /// <summary>Fails the plan for a binding of the multi-binding that reads another element's layout (ENGINE-588).</summary>
    private static bool ReadsLayout(PlanRecorder plan, AvaloniaObject target, AvaloniaProperty property, List<string?>? descriptions)
    {
        if (descriptions?.FirstOrDefault(description => Layout(target, description) is not null) is not { } layout)
        {
            return false;
        }

        plan.Fail($"{target.GetType().Name}.{property.Name} is bound with a MultiBinding that reads {layout}, which Avalonia's layout gives {Layout(target, layout)} at the page's size and the plan cannot know before the page is laid out");
        return true;
    }

    /// <summary>The name of the element whose layout the binding reads (<c>#Frame.Bounds</c>), a value Avalonia's layout gives it, or nothing.</summary>
    private static string? Layout(AvaloniaObject target, string? description) =>
        description is not null && ElementBindings.Parse(description) is { Success: true } match && match.Groups["property"].Value == nameof(Visual.Bounds)
        && ElementBindings.ElementOf(target, description) is Visual element
            ? element.Name ?? element.GetType().Name
            : null;

    /// <summary>Whether every render gives the binding the value it has now: its sources are app state or constants of its templated control.</summary>
    private static bool Constant(BindingExpressionBase expression, AvaloniaObject target) =>
        BindingSources.IsConstant(expression, target) || TemplateBindings.ReadsConstantTemplate(target, expression);

    private static PropertyInfo? Member(Type type, string name) => type.GetRuntimeProperties().FirstOrDefault(property => property.Name == name);

    public static ValueGetter Getter(SlotSpec spec, Runtime.Slots.MemberPaths paths)
    {
        var converter = ImmutableInterlocked.GetOrAdd(ref _resolved, spec.Argument!, Resolve);
        return Getter(MultiArguments.Sources(spec, paths), converter, spec.Values[1] == "null" ? null : spec.Values[0], Type.GetType(spec.Values[2], throwOnError: true)!);
    }

    private static ValueGetter Getter(ValueGetter[] sources, IMultiValueConverter converter, object? parameter, Type target) => scope =>
    {
        Runtime.Slots.PlanConverters.EnsureReady();
        var value = BindingNotification.ExtractValue(converter.Convert([.. sources.Select(source => source(scope))], target, parameter, CultureInfo.CurrentCulture));
        return value == AvaloniaProperty.UnsetValue || value == BindingOperations.DoNothing ? null : value;
    };

    private static string? Reference(IMultiValueConverter converter)
    {
        if (converter is StringFormatMultiValueConverter format)
        {
            var inner = format.Inner is null ? string.Empty : BoundConverters.Reference(format.Inner);
            return inner is null ? null : "format:" + inner + "\n" + format.Format;
        }

        return BoundConverters.Reference(converter);
    }

    private static IMultiValueConverter Resolve(string reference)
    {
        if (!reference.StartsWith("format:", StringComparison.Ordinal))
        {
            return (IMultiValueConverter)BoundConverters.Rebuild(reference);
        }

        var line = reference.IndexOf('\n', StringComparison.Ordinal);
        var inner = reference[7..line];
        return new StringFormatMultiValueConverter(reference[(line + 1)..], inner.Length == 0 ? null : (IMultiValueConverter)BoundConverters.Rebuild(inner));
    }
}

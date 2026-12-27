using Avalonia;
using Avalonia.Data;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// The local bindings a plan reads: a property's own binding to its data context, kept visible while a variant sets a
/// value above it (<see cref="Override"/>).
/// </summary>
internal static class LocalBindings
{
    [ThreadStatic]
    private static Dictionary<(AvaloniaObject, AvaloniaProperty), BindingExpressionBase>? _held;

    [ThreadStatic]
    private static Dictionary<(AvaloniaObject, AvaloniaProperty), BindingExpressionBase>? _probed;

    public static BindingExpressionBase? Of(AvaloniaObject target, AvaloniaProperty property) =>
        _held?.GetValueOrDefault((target, property)) is { } held ? held : Own(target, property);

    /// <summary>The property's own local binding, not one held while a value is set above it (<see cref="Override"/>).</summary>
    public static BindingExpressionBase? Own(AvaloniaObject target, AvaloniaProperty property) =>
        _held?.ContainsKey((target, property)) == true ? null
        : _probed?.GetValueOrDefault((target, property)) is { } probed ? probed
        : BindingOperations.GetBindingExpressionBase(target, property) is { } expression
        && expression.GetType().Name is "BindingExpression" or "TypedBindingExpression`2"
        && Followable(expression)
        && !BindingSources.IsConstant(expression, target)
            ? expression
            : null;

    /// <summary>
    /// Whether the plan reads a binding as the property's own: a local one, or one a style's setter gives the property from
    /// a member path of the target's data context, which binds every control the style matches as a local binding would.
    /// </summary>
    private static bool Followable(BindingExpressionBase expression) =>
        BindingFormats.Priority(expression) switch
        {
            BindingPriority.LocalValue => true,
            BindingPriority.Style or BindingPriority.StyleTrigger => expression is IDescription { Description: { } path } && ElementBindings.IsSimplePath(path),
            _ => false,
        };

    public static bool IsBound(AvaloniaObject target, AvaloniaProperty property) => Of(target, property) is not null;

    /// <summary>Whether the plan follows the property's value from the model: its own binding, or a multi-binding of model values (ENGINE-960).</summary>
    public static bool Follows(AvaloniaObject target, AvaloniaProperty property) => IsBound(target, property) || MultiBindings.Follows(target, property);

    /// <summary>Whether a value is set above the property's binding while a variant is written (<see cref="Override"/>), as a stand-in fills an empty list.</summary>
    public static bool IsHeld(AvaloniaObject target, AvaloniaProperty property) => _held?.ContainsKey((target, property)) == true;

    /// <summary>Whether the property has a binding at all, including one that has not produced a value.</summary>
    public static bool HasBinding(AvaloniaObject target, AvaloniaProperty property) => BindingOperations.GetBindingExpressionBase(target, property) is not null;

    /// <summary>
    /// Sets a value above the property's binding while a variant is written, and keeps the binding visible to the plan,
    /// which Avalonia hides under a higher priority value.
    /// </summary>
    /// <remarks>
    /// A binding that writes to its source would write the value set above it into the model; the model gets its value
    /// back when the override ends, written through the same binding.
    /// </remarks>
    public static IDisposable? Override(AvaloniaObject target, AvaloniaProperty property, object? value)
    {
        var binding = Of(target, property);
        var original = BindingOperations.GetBindingExpressionBase(target, property) is { } any && BindingModes.WritesToSource(any) ? new Original(target.GetValue(property)) : null;
        var lease = target.SetValue(property, value, BindingPriority.Animation);
        if (binding is null && original is null)
        {
            return lease;
        }

        var outer = _held?.GetValueOrDefault((target, property));
        if (binding is not null)
        {
            (_held ??= [])[(target, property)] = binding;
        }

        return new HeldBinding(target, property, lease, original, outer);
    }

    /// <summary>
    /// Sets a value above the property's binding while the plan checks that its slots hold for another value, the binding
    /// still the property's own, so the parts that show it still read it as a slot; a binding that writes to its source
    /// gets the model's value back when the probe ends.
    /// </summary>
    public static IDisposable Probe(AvaloniaObject target, AvaloniaProperty property, object? value)
    {
        var binding = Own(target, property);
        var original = BindingOperations.GetBindingExpressionBase(target, property) is { } any && BindingModes.WritesToSource(any) ? new Original(target.GetValue(property)) : null;
        var outer = _probed?.GetValueOrDefault((target, property));
        var lease = target.SetValue(property, value, BindingPriority.Animation);
        if (binding is not null)
        {
            (_probed ??= [])[(target, property)] = binding;
        }

        return new Probed(target, property, lease, original, outer);
    }

    private sealed record Original(object? Value);

    private sealed class Probed(AvaloniaObject target, AvaloniaProperty property, IDisposable? lease, Original? original, BindingExpressionBase? outer) : IDisposable
    {
        public void Dispose()
        {
            if (outer is not null)
            {
                _probed![(target, property)] = outer;
            }
            else
            {
                _probed?.Remove((target, property));
            }

            lease?.Dispose();
            if (original is not null && !Equals(target.GetValue(property), original.Value))
            {
                target.SetValue(property, original.Value, BindingPriority.Animation)?.Dispose();
            }
        }
    }

    private sealed class HeldBinding(AvaloniaObject target, AvaloniaProperty property, IDisposable? lease, Original? original, BindingExpressionBase? outer) : IDisposable
    {
        public void Dispose()
        {
            if (outer is not null)
            {
                _held![(target, property)] = outer;
            }
            else
            {
                _held?.Remove((target, property));
            }

            lease?.Dispose();
            if (original is not null && !Equals(target.GetValue(property), original.Value))
            {
                target.SetValue(property, original.Value, BindingPriority.Animation)?.Dispose();
            }
        }
    }
}

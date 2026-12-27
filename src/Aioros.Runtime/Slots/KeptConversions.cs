using System.Collections.Frozen;
using System.Globalization;
using Aioros.Runtime.Rendering;

namespace Aioros.Runtime.Slots;

/// <summary>
/// The source of a value a converter keeps (a brush from a static table of colours, ENGINE-973), learned per value of
/// the source the compiled page held (<see cref="LearnedNode"/>): a value the page did not hold reads as the learned
/// value whose converted result is the very same instance, the converter run for both on the request's thread as
/// Avalonia's binding runs it, and nothing it gives is read, so a brush the engine's thread made is only compared. A
/// value whose result no learned value gave reads as itself, which the plan then misses. The slot's path is the
/// source's, its argument and its first four values the converter's (a <c>convert</c> slot) and the rest the learned
/// keys of plain values (a number, a text, a flag).
/// </summary>
public static class KeptConversions
{
    /// <summary>The kind of the slot.</summary>
    public const string Kind = "kept-convert";

    /// <summary>The slot of a kept value's source, or nothing when a learned key is not a plain value the plan can read back.</summary>
    public static SlotSpec? Spec(SlotSpec convert, IReadOnlyList<string> keys)
    {
        ArgumentNullException.ThrowIfNull(convert);
        ArgumentNullException.ThrowIfNull(keys);
        return keys.All(key => TryRead(key, out _)) ? convert with { Kind = Kind, Values = [.. convert.Values, .. keys] } : null;
    }

    internal static ValueGetter Getter(SlotSpec spec, PlanSlotResolver slots)
    {
        var source = slots.Paths.Getter(spec.Path!);
        var convert = slots.Getter(spec with { Kind = "convert", Path = string.Empty, Values = spec.Values[..4] });
        var learned = spec.Values[4..].Select(static key => TryRead(key, out var value) ? value : null).ToArray();
        var keys = spec.Values[4..].ToFrozenSet(StringComparer.Ordinal);
        return scope =>
        {
            var value = source(scope);
            if (keys.Contains(LearnedNode.KeyOf(value)) || convert(value) is not { } kept)
            {
                return value;
            }

            return learned.FirstOrDefault(other => ReferenceEquals(convert(other), kept)) is { } same ? same : value;
        };
    }

    /// <summary>Reads back a learned key of a plain value: none, a number, a text or a flag (<see cref="LearnedNode.KeyOf"/>).</summary>
    private static bool TryRead(string key, out object? value)
    {
        value = null;
        if (key.Length == 0)
        {
            return true;
        }

        var colon = key.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0 || Type.GetType(key[..colon]) is not { } type || !(type.IsPrimitive || type == typeof(string) || type == typeof(decimal)))
        {
            return false;
        }

        try
        {
            value = Convert.ChangeType(key[(colon + 1)..], type, CultureInfo.InvariantCulture);
            return LearnedNode.KeyOf(value) == key;
        }
        catch (Exception error) when (error is FormatException or OverflowException or InvalidCastException)
        {
            return false;
        }
    }
}

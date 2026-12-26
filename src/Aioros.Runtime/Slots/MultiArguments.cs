using System.Globalization;
using Aioros.Runtime.Rendering;

namespace Aioros.Runtime.Slots;

/// <summary>
/// The arguments of a <c>multi</c> slot: the paths it reads from the model, separated by <c>|</c>, and the constants a
/// binding with an <c>x:Static</c> source gives (ENGINE-851), each written in their place as <c>=index</c> and kept after
/// the slot's three values as its type and its invariant text, which a number, a text or a flag has, each a type <see cref="PlanTypes"/> names.
/// </summary>
public static class MultiArguments
{
    /// <summary>The values of the slot that come before its constants: the parameter, the parameter's kind and the target type.</summary>
    public const int Leading = 3;

    /// <summary>The place of the constant at this index among the slot's paths.</summary>
    public static string Constant(int index) => "=" + index.ToString(CultureInfo.InvariantCulture);

    /// <summary>The type and the invariant text a constant is kept as, or nothing for a constant no text gives back.</summary>
    public static (string Type, string Text)? Kept(object? value) => value switch
    {
        string text => (typeof(string).FullName!, text),
        bool or int or long or float or double or decimal => (value.GetType().FullName!, Convert.ToString(value, CultureInfo.InvariantCulture)!),
        _ => null,
    };

    /// <summary>The getters of the slot's arguments: each path read from the scope, each constant as it was kept.</summary>
    public static ValueGetter[] Sources(SlotSpec spec, MemberPaths paths)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(paths);
        return [.. spec.Path!.Split('|').Select(path => path.StartsWith('=') ? Held(spec, int.Parse(path.AsSpan(1), CultureInfo.InvariantCulture)) : paths.Getter(path))];
    }

    private static ValueGetter Held(SlotSpec spec, int index)
    {
        var type = PlanTypes.Find(spec.Values[Leading + (2 * index)]) ?? throw new InvalidOperationException($"The constant type '{spec.Values[Leading + (2 * index)]}' is not found.");
        var text = spec.Values[Leading + (2 * index) + 1];
        var value = type == typeof(string) ? text : Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
        return _ => value;
    }
}

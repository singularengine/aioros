using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// A bound value read as a flag the way an Avalonia binding gives it to a <c>bool</c> property (the runtime's resolver
/// reads it). The spec's values are the negations (<c>not</c>, or <c>not-not</c> for <c>!!Path</c>), the default and
/// whether the slot is the flag's complement.
/// </summary>
internal static class Flags
{
    public static Slot Of(string path, bool negate, bool fallback, bool complement = false) => Of(path, negate ? "not" : string.Empty, fallback, complement);

    /// <summary>The flag of a path written with the negations of its binding (<see cref="PlanRecorder.FlagPath"/>): <c>!Path</c>, <c>!!Path</c> or <c>Path</c>.</summary>
    public static Slot Logical(string path, bool fallback, bool complement = false) => path switch
    {
        ['!', '!', .. var doubled] => Of(doubled, "not-not", fallback, complement),
        ['!', .. var negated] => Of(negated, "not", fallback, complement),
        _ => Of(path, string.Empty, fallback, complement),
    };

    private static Slot Of(string path, string negations, bool fallback, bool complement) =>
        Slots.Of(new SlotSpec("flag", path) { Values = [negations, fallback ? "true" : "false", complement ? "complement" : string.Empty] });
}

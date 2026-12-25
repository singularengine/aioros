using System.Collections.Immutable;

namespace Aioros.Pages;

/// <summary>
/// A member of a page's or a layout's model whose state the web carries across posts, as the generator found it in the
/// model (or resolved it from <c>a:Web.Keep</c>) against the XAML's <c>x:DataType</c>: the slot of the model it belongs
/// to among the page's models, its path from that model, and code that reads its value as text and writes it back from
/// text into the member's storage, running no setter or change hook where the build can name the storage.
/// </summary>
/// <param name="Slot">The index of the model among the page's models: its layouts', then its own.</param>
/// <param name="Path">The member's path from the model, dotted for a member of a member.</param>
/// <param name="Read">Reads the member's value from the model as its invariant text, <see langword="null"/> for a null value.</param>
/// <param name="Write">Writes a value read from its text into the model, or returns <see langword="false"/> when the text is not one of the member's values.</param>
public sealed record KeptMember(int Slot, string Path, Func<object, string?> Read, Func<object, string?, bool> Write)
{
    /// <summary>Whether the member is a collection, whose text is a list of at most <see cref="KeptValues.MaxItems"/> items.</summary>
    public bool Collection { get; init; }

    /// <summary>
    /// Writes a value through the member's setter, as a binding would, so its change hooks run: how a member is restored,
    /// after the others, when its hooks build state that does not travel (<see cref="Replays"/>, <see cref="Builds"/>).
    /// </summary>
    public Func<object, string?, bool>? Replay { get; init; }

    /// <summary>Whether the member's hooks build state the page never carries, so it is always restored through <see cref="Replay"/>.</summary>
    public bool Replays { get; init; }

    /// <summary>The paths of the members of the same model its hooks build, so it is restored through <see cref="Replay"/> when a post left one of them out for its size.</summary>
    public ImmutableArray<string> Builds { get; init; } = [];
}

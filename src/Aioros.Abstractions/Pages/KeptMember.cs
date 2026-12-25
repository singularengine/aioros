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
}

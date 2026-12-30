namespace Aioros.Avalonia.Html.Variants;

/// <summary>
/// The case the plan's expansions write a control for: each expanded property's name with the value it is written with,
/// equal to another case of equal values, as a binding reads a value again as a new instance (a <c>Uri</c>, a boxed flag).
/// </summary>
internal sealed class WriteCase(IReadOnlyList<(string Name, object? Value)> entries) : IEquatable<WriteCase>
{
    public bool Equals(WriteCase? other) =>
        other is not null && other.Entries.Count == Entries.Count
        && Entries.Zip(other.Entries).All(static pair => pair.First.Name == pair.Second.Name && Equals(pair.First.Value, pair.Second.Value));

    public override bool Equals(object? obj) => Equals(obj as WriteCase);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var (name, value) in Entries)
        {
            hash.Add(name, StringComparer.Ordinal);
            hash.Add(value);
        }

        return hash.ToHashCode();
    }

    private IReadOnlyList<(string Name, object? Value)> Entries => entries;
}

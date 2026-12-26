using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>A strand of 40 lines beside its line numbers, opened at its bound offset, as the lab's Helix shows its bases.</summary>
public sealed partial class Strand : ObservableObject
{
    public IReadOnlyList<string> Numbers { get; } = [.. Enumerable.Range(0, 40).Select(static index => (index * 60 + 1).ToString(System.Globalization.CultureInfo.InvariantCulture))];

    public IReadOnlyList<string> Lines { get; } = [.. Enumerable.Range(0, 40).Select(static index => "ACGT line " + index)];

    [ObservableProperty]
    private Vector _scrollOffset = new(0, 200);
}

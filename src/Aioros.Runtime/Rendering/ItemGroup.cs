namespace Aioros.Runtime.Rendering;

/// <summary>A group of a grouped list's items, in the list's order: its key and how many of the items, which follow it, it holds.</summary>
public sealed record ItemGroup(object? Key, int Count);

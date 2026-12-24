using System;
using System.Collections.Immutable;

namespace Aioros.Generators.Pages;

/// <summary>
/// The value types Avalonia's <c>Animation</c> registers an animator for, by full name: the numbers and the types its
/// static constructor registers, as Avalonia 12.2.1 does. A property is animated when its type is one of them or
/// derives from or implements one. A test compares the list with the animators the referenced Avalonia registers
/// (GENERATOR-438), so an upgrade that changes them fails the build until the list follows.
/// </summary>
internal static class AvaloniaAnimators
{
    public static ImmutableHashSet<string> Types { get; } = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.Boolean", "System.Byte", "System.Int16", "System.Int32", "System.Int64", "System.UInt16", "System.UInt32", "System.UInt64",
        "System.Single", "System.Double", "System.Decimal",
        "Avalonia.Media.IEffect", "Avalonia.Media.BoxShadow", "Avalonia.Media.BoxShadows", "Avalonia.Media.IBrush", "Avalonia.CornerRadius", "Avalonia.Media.Color",
        "Avalonia.Media.FontVariationSettings", "Avalonia.Vector", "Avalonia.Point", "Avalonia.Rect", "Avalonia.RelativePoint", "Avalonia.RelativeScalar", "Avalonia.Size", "Avalonia.Thickness");
}

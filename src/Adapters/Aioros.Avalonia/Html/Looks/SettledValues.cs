using Avalonia;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// The value a property settles at once the animations and transitions running on it end, the one value the web writes
/// at rest under the keyframes that animate it: its value below the animations' priority (<c>GetBaseValue</c>, Avalonia
/// 12.2.1 <c>src/Avalonia.Base/PropertyStore/ValueStore.cs:397</c>), read whether or not a transition has started yet,
/// else, where no value of its own or a style's gives it one, its effective value when nothing animates it, or what it
/// would inherit or its type's default, which <c>GetBaseValue</c> does not give.
/// </summary>
internal static class SettledValues
{
    public static object? Of(AvaloniaObject owner, AvaloniaProperty property) =>
        owner.GetBaseValue(property) is var settled && settled != AvaloniaProperty.UnsetValue ? settled
        : !owner.IsAnimating(property) ? owner.GetValue(property)
        : property.Inherits && Parent(owner) is { } parent ? Of(parent, property)
        : property.GetMetadata(owner.GetType()) is IStyledPropertyMetadata metadata ? metadata.DefaultValue : owner.GetValue(property);

    public static T Of<T>(AvaloniaObject owner, StyledProperty<T> property) => Of(owner, (AvaloniaProperty)property) is T value ? value : default!;

    private static AvaloniaObject? Parent(AvaloniaObject owner) =>
        (owner as Visual)?.GetVisualParent() ?? (owner as ILogical)?.LogicalParent as AvaloniaObject;
}

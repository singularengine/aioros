using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using Aioros.Generators.Pages;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Layout;

namespace Aioros.Avalonia.Tests.Motion;

public sealed class KeyFrameAnimatorsTests
{
    [Fact]
    [Trait("AC", "GENERATOR-438")]
    public void TheAnimatedTypesFollowTheReferencedAvalonia()
    {
        var registry = (IEnumerable)typeof(Animation).GetField("Animators", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        var entries = registry.Cast<ITuple>().Select(entry => (Condition: (Func<AvaloniaProperty, bool>)entry[0]!, Animator: (Type)entry[1]!)).ToList();
        var registered = entries.Select(entry => Animated(entry.Animator).FullName!).ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(entries);
        Assert.Equal(registered.Order(StringComparer.Ordinal), AvaloniaAnimators.Types.Order(StringComparer.Ordinal));
        Assert.DoesNotContain(entries, entry => entry.Condition(Layoutable.HorizontalAlignmentProperty) || entry.Condition(Visual.RenderTransformProperty));
    }

    private static readonly Type Animator = typeof(Animation).Assembly.GetType("Avalonia.Animation.Animators.Animator`1", throwOnError: true)!;

    private static Type Animated(Type animator)
    {
        for (var type = animator; type is not null; type = type.BaseType)
        {
            if (type is { IsGenericType: true } && type.GetGenericTypeDefinition() == Animator)
            {
                return type.GetGenericArguments()[0];
            }
        }

        throw new InvalidOperationException($"{animator} animates no value type Avalonia names");
    }
}

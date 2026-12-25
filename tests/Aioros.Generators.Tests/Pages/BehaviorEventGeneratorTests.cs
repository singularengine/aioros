using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.Pages;

public sealed class BehaviorEventGeneratorTests
{
    private const string Interactivity = """
        namespace Avalonia.Xaml.Interactivity
        {
            public abstract class Behavior : Avalonia.AvaloniaObject
            {
                protected virtual void OnAttached() { }
            }
            public abstract class Behavior<T> : Behavior where T : Avalonia.AvaloniaObject
            {
                public T? AssociatedObject { get; }
            }
        }
        """;

    private static List<string> Sites(GeneratorResult result) =>
        [.. result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal)).Split('\n').Select(static line => line.Trim()).Where(static line => line.StartsWith("new(typeof(", StringComparison.Ordinal))];

    private static List<int> Lines(GeneratorResult result, string id) =>
        [.. result.Diagnostics.Where(diagnostic => diagnostic.Id == id).Select(static diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1).Order()];

    [Fact]
    [Trait("AC", "GENERATOR-622")]
    public void ARoutedHandlerAddedOnAnElementsNameThatAvaloniasGeneratorDeclaresIsFollowed()
    {
        var result = new GeneratorHarness()
            .Source(WebEventGeneratorTests.Avalonia)
            .Source("""
                using Avalonia.Controls;
                using Avalonia.Input;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    public HomePage()
                    {
                        Sheet.AddHandler(InputElement.TappedEvent, (_, _) => { });
                        Sheet.AddHandler(InputElement.KeyDownEvent, (_, _) => { });
                    }
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                  <Border Name="Sheet" />
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();

        Assert.Equal(["new(typeof(global::App.Pages.HomePage), 't') { File = @\"/app/Pages/Page.axaml\", Line = 4, Column = 4 },"], Sites(result));
        Assert.Equal([11], Lines(result, "AIOROS066"));
        Assert.Empty(Lines(result, "AIOROS067"));
    }

    [Fact]
    [Trait("AC", "GENERATOR-623")]
    public void AnEventTriggerBehaviorOnAnInputEventIsNamedAtBuildTime()
    {
        var result = new GeneratorHarness()
            .Source(WebEventGeneratorTests.Avalonia)
            .Source("""
                using Avalonia.Controls;

                namespace App.Pages;

                public partial class HomePage : UserControl { }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                  <Border>
                    <i:Interaction.Behaviors>
                      <ia:EventTriggerBehavior EventName="Tapped" />
                    </i:Interaction.Behaviors>
                  </Border>
                  <Border>
                    <i:Interaction.Behaviors>
                      <ia:EventTriggerBehavior EventName="PointerMoved" />
                    </i:Interaction.Behaviors>
                  </Border>
                  <Border>
                    <i:Interaction.Behaviors>
                      <ia:EventTriggerBehavior EventName="Tapped" SourceObject="{Binding #Other}" />
                    </i:Interaction.Behaviors>
                  </Border>
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\" xmlns:i=\"using:Avalonia.Xaml.Interactivity\" xmlns:ia=\"using:Avalonia.Xaml.Interactions.Core\"")
            .Run();

        Assert.Equal(["new(typeof(global::App.Pages.HomePage), 't') { File = @\"/app/Pages/Page.axaml\", Line = 4, Column = 4 },"], Sites(result));
        Assert.Equal([11], Lines(result, "AIOROS066"));
        Assert.Equal([16], Lines(result, "AIOROS067"));
    }

    [Fact]
    [Trait("AC", "GENERATOR-624")]
    public void AnInputHandlerOfAnAppsOwnBehaviorIsReported()
    {
        var result = new GeneratorHarness()
            .Source(WebEventGeneratorTests.Avalonia)
            .Source(Interactivity)
            .Source("""
                using Avalonia.Controls;
                using Avalonia.Input;
                using Avalonia.Xaml.Interactivity;

                namespace App.Behaviors;

                public sealed class SendOnEnter : Behavior<TextBox>
                {
                    protected override void OnAttached()
                    {
                        AssociatedObject?.AddHandler(InputElement.KeyDownEvent, (_, _) => { });
                        AssociatedObject!.Tapped += (_, _) => { };
                    }
                }
                """, "Behaviors/SendOnEnter.cs")
            .Run();

        Assert.Equal([11], Lines(result, "AIOROS066"));
        Assert.Equal([12], Lines(result, "AIOROS067"));
        Assert.Empty(Sites(result));
    }
}

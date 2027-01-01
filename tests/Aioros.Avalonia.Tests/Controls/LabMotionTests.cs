using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class LabMotionTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "MOTION-46")]
    public async Task AnimationsOfATransformsMembersPlayTogetherAsync()
    {
        var page = await fixture.CompileAsync("""
            <Canvas Width="1200" Height="400">
              <Canvas.Styles>
                <Style Selector="Panel.fish">
                  <Style.Animations>
                    <Animation Duration="0:0:22" IterationCount="Infinite">
                      <KeyFrame Cue="0%"><Setter Property="TranslateTransform.X" Value="-140" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="TranslateTransform.X" Value="1360" /></KeyFrame>
                    </Animation>
                    <Animation Duration="0:0:3" IterationCount="Infinite" PlaybackDirection="Alternate">
                      <KeyFrame Cue="0%"><Setter Property="TranslateTransform.Y" Value="-10" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="TranslateTransform.Y" Value="12" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
              </Canvas.Styles>
              <Panel Classes="fish" Canvas.Top="100" Width="40" Height="20" Background="Orange" />
            </Canvas>
            """);

        Assert.Contains("@property --aioros-m3x{syntax:\"<number>\";inherits:false;initial-value:0}", page.Css, StringComparison.Ordinal);
        Assert.Matches("@keyframes a[0-9a-f]+\\{0%\\{--aioros-m3x:-140;\\}100%\\{--aioros-m3x:1360;\\}\\}", page.Css);
        Assert.Matches("@keyframes a[0-9a-f]+\\{0%\\{--aioros-m3y:-10;\\}100%\\{--aioros-m3y:12;\\}\\}", page.Css);
        Assert.Matches("animation:a[0-9a-f]+ 22000ms [^,]*,a[0-9a-f]+ 3000ms [^;]*alternate none;transform:[^;]*translate\\(calc\\(var\\(--aioros-m3x\\)\\*1px\\),calc\\(var\\(--aioros-m3y\\)\\*1px\\)\\)", page.Css);
    }

    [Fact]
    [Trait("AC", "MOTION-47")]
    public async Task ASelfDrawnControlsAnimatedNumberPlaysAsFramesAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="m|LevelBar.grow">
                  <Style.Animations>
                    <Animation Duration="0:0:0.5" FillMode="Both">
                      <KeyFrame Cue="0%"><Setter Property="Level" Value="0" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="Level" Value="1" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
              </StackPanel.Styles>
              <m:LevelBar Classes="grow" Width="200" Height="20" Level="0.5" />
              <m:LevelBar Width="200" Height="20" Level="0.5"><m:LevelBar.Transitions><Transitions><DoubleTransition Property="Level" Duration="0:0:0.3" /></Transitions></m:LevelBar.Transitions></m:LevelBar>
            </StackPanel>
            """);
        var html = EngineFixture.Body(page);
        var frames = Regex.Matches(html, "<svg class=\"dff [^\"]+\"[^>]*><path d=\"M0 0L([0-9.]+) 0").Select(static match => double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();

        Assert.Equal(12, frames.Length);
        Assert.Equal(200, frames[^1]);
        Assert.True(frames.Zip(frames.Skip(1)).All(static pair => pair.First < pair.Second));
        Assert.Contains("@keyframes dfrest{0%{opacity:0}100%{opacity:0}}", page.Css, StringComparison.Ordinal);
        Assert.Contains(page.Warnings, static warning => warning.Contains("LevelBar eases Level in its Render", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "MOTION-48")]
    public async Task AToggleCheckedLookOfItsContentFollowsEachToggleAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Steps}">
              <ItemsControl.Styles>
                <Style Selector="Border.led"><Setter Property="Opacity" Value="0" /><Setter Property="Width" Value="20" /><Setter Property="Height" Value="20" /></Style>
                <Style Selector="ToggleButton.step:checked Border.led"><Setter Property="Opacity" Value="1" /></Style>
              </ItemsControl.Styles>
              <ItemsControl.ItemsPanel><ItemsPanelTemplate><UniformGrid Rows="1" /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Beat"><ToggleButton Classes="step" IsChecked="{Binding IsOn}"><Border Classes="led" Background="Orange" /></ToggleButton></DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var page = await fixture.PlansLikeAvaloniaAsync(Body, Sequence.First, Sequence.Second);

        Assert.Matches("\\.h[0-9a-f]+:has\\(>input:checked\\) \\.d[0-9a-f]+\\{opacity:1!important;\\}", page.Css);
    }

    [Fact]
    [Trait("AC", "MOTION-49")]
    public async Task AnItemsLookByItsPlaceIsLearnedForEveryPlaceAStepRepeatsAsync()
    {
        const string Body = """
            <ItemsControl Classes="specks" ItemsSource="{Binding Steps}">
              <ItemsControl.Styles>
                <Style Selector="Border.speck"><Setter Property="Opacity" Value="0.35" /><Setter Property="Width" Value="20" /><Setter Property="Height" Value="20" /><Setter Property="Background" Value="Teal" /></Style>
                <Style Selector="ItemsControl.specks ContentPresenter:nth-child(3n) Border.speck">
                  <Style.Animations>
                    <Animation Duration="0:0:4" IterationCount="Infinite" PlaybackDirection="Alternate">
                      <KeyFrame Cue="0%"><Setter Property="Opacity" Value="0.1" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="Opacity" Value="0.7" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
              </ItemsControl.Styles>
              <ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Beat"><Border Classes="speck" /></DataTemplate></ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var page = await fixture.PlansLikeAvaloniaAsync(Body, Sequence.First, Sequence.Seven);
        var classes = Regex.Matches(EngineFixture.Body(page, Sequence.Seven), "<div class=\"([^\"]+)\"></div>").Select(static match => match.Groups[1].Value).ToArray();

        Assert.Equal(7, classes.Length);
        Assert.Equal([2, 5], classes.Index().Where(entry => entry.Item != classes[0]).Select(static entry => entry.Index));
    }

    [Fact]
    [Trait("AC", "MOTION-50")]
    public async Task AnAnimationAPagesCodeRunsEndsAsItEndsOnTheDesktopAsync()
    {
        const string Body = """<m:FlyingShelf />""";
        var model = new Meter();
        var html = await fixture.HtmlAsync(Body, model);
        var add = Regex.Match(html, "value=\"(\\d+\\|)\"[^>]*>Add</button>").Groups[1].Value;

        var outcome = await fixture.PostAsync(Body, model, ("_btn", add));
        var after = EngineFixture.Body(outcome.Page!, model);

        Assert.NotEmpty(add);
        Assert.DoesNotContain("#ff0000", outcome.Page!.Css + after, StringComparison.Ordinal);
        Assert.Matches("<div class=\"(k[0-9a-f]+)\">1 added</div>", after);
        Assert.DoesNotMatch($"\\.{Regex.Match(after, "<div class=\"(k[0-9a-f]+)\">1 added").Groups[1].Value}\\{{[^}}]*opacity:0[;}}]", outcome.Page.Css);
    }

    [Fact]
    [Trait("AC", "MOTION-114")]
    public async Task ATransitionOfASizeLimitAnimatesItWithTheBorderAndPaddingItSqueezesAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="Border.card"><Setter Property="MaxHeight" Value="220" /></Style>
                <Style Selector="Border.card.gone"><Setter Property="MaxHeight" Value="0" /></Style>
              </StackPanel.Styles>
              <Border Classes="card gone" Padding="16,14" BorderThickness="1" BorderBrush="Gray">
                <Border.Transitions><Transitions><DoubleTransition Property="MaxHeight" Duration="0:0:0.34" Delay="0:0:0.22" Easing="CubicEaseInOut" /></Transitions></Border.Transitions>
                <TextBlock Text="Card" />
              </Border>
            </StackPanel>
            """);

        var rule = Regex.Match(page.Css, "\\{(?<rule>[^}]*transition:max-height[^}]*)\\}").Groups["rule"].Value;

        Assert.Matches("transition:max-height 340ms (?<easing>cubic-bezier\\([^()]*\\)) 220ms,padding 340ms \\k<easing> 220ms,border-width 340ms \\k<easing> 220ms;", rule);
        Assert.Contains("max-height:0px;", rule, StringComparison.Ordinal);
        Assert.Contains("border-width:0px 1px 0px 1px;", rule, StringComparison.Ordinal);
        Assert.Contains("padding:0px 16px 0px 16px;", rule, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MOTION-115")]
    public async Task AKeyFrameOfASizeLimitIsWrittenAsALengthWithTheBorderAndPaddingItSqueezesAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="Border.grows">
                  <Style.Animations>
                    <Animation Duration="0:0:0.5">
                      <KeyFrame Cue="0%"><Setter Property="MaxHeight" Value="0" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="MaxHeight" Value="400" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
              </StackPanel.Styles>
              <Border Classes="grows" Padding="8"><TextBlock Text="Row" /></Border>
            </StackPanel>
            """);

        Assert.Matches("@keyframes a[0-9a-f]+\\{0%\\{max-height:0px;padding:0px 8px 0px 8px;\\}100%\\{max-height:400px;\\}\\}", page.Css);
    }

    [Fact]
    [Trait("AC", "MOTION-117")]
    public async Task AStaggerByPlaceHoldsBesideStylesThatCountOtherListsChildrenAsync()
    {
        const string Body = """
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="ListBox.toggle-group > ListBoxItem:nth-last-child(1)"><Setter Property="CornerRadius" Value="0,6,6,0" /></Style>
                <Style Selector="Expander:nth-last-child(1)"><Setter Property="Margin" Value="0,0,0,4" /></Style>
              </StackPanel.Styles>
              <ItemsControl Classes="strip" ItemsSource="{Binding Chats}">
                <ItemsControl.Styles>
                <Style Selector="ItemsControl.strip > ContentPresenter:nth-child(1)">
                  <Style.Animations>
                    <Animation Duration="0:0:0.5" FillMode="Both" Delay="0:0:0.36">
                      <KeyFrame Cue="0%"><Setter Property="Opacity" Value="0" /><Setter Property="TranslateTransform.Y" Value="10" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="Opacity" Value="1" /><Setter Property="TranslateTransform.Y" Value="0" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
                <Style Selector="ItemsControl.strip > ContentPresenter:nth-child(2)">
                  <Style.Animations>
                    <Animation Duration="0:0:0.5" FillMode="Both" Delay="0:0:0.42">
                      <KeyFrame Cue="0%"><Setter Property="Opacity" Value="0" /><Setter Property="TranslateTransform.Y" Value="10" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="Opacity" Value="1" /><Setter Property="TranslateTransform.Y" Value="0" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
                <Style Selector="ItemsControl.strip > ContentPresenter:nth-child(3)">
                  <Style.Animations>
                    <Animation Duration="0:0:0.5" FillMode="Both" Delay="0:0:0.48">
                      <KeyFrame Cue="0%"><Setter Property="Opacity" Value="0" /><Setter Property="TranslateTransform.Y" Value="10" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="Opacity" Value="1" /><Setter Property="TranslateTransform.Y" Value="0" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
                <Style Selector="ItemsControl.strip > ContentPresenter:nth-child(4)">
                  <Style.Animations>
                    <Animation Duration="0:0:0.5" FillMode="Both" Delay="0:0:0.54">
                      <KeyFrame Cue="0%"><Setter Property="Opacity" Value="0" /><Setter Property="TranslateTransform.Y" Value="10" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="Opacity" Value="1" /><Setter Property="TranslateTransform.Y" Value="0" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
                </ItemsControl.Styles>
                <ItemsControl.ItemsPanel><ItemsPanelTemplate><UniformGrid Columns="4" /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:StripChat"><Border Padding="14" Margin="0,0,10,0" Background="Teal"><TextBlock Text="{Binding Title}" /></Border></DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;

        var page = await fixture.PlansLikeAvaloniaAsync(Body, ChatStrip.Four, ChatStrip.Six);
        var html = EngineFixture.Body(page, ChatStrip.Six);
        string Delay(string title) => Regex.Match(page.Css, "\\." + Regex.Match(html, "class=\"c eb (k[0-9a-f]+)\"><div class=\"c k[0-9a-f]+\"><div class=\"k[0-9a-f]+\">" + title + "<").Groups[1].Value + "\\{animation:a\\w+ 500ms [^ ]+ (\\d+)ms").Groups[1].Value;

        Assert.Equal(["360", "420", "480", "540"], [Delay("Docs"), Delay("Demos"), Delay("Forge"), Delay("Pulse")]);
        Assert.Empty(Delay("Reef"));
        Assert.Contains(">Reef<", html, StringComparison.Ordinal);
    }
}

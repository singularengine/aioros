using Microsoft.Extensions.DependencyInjection;
using Aioros.Runtime.Rendering;
using Aioros.Pages;
using Aioros.Runtime.Slots;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class PlanReachTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-160")]
    public async Task HiddenControlsAreNotCheckedAsync()
    {
        var planned = await fixture.PlansLikeAvaloniaAsync(
            """<StackPanel><TextBlock Text="shown" /><TextBlock Text="hidden" MaxWidth="{Binding Size}" IsVisible="False" /></StackPanel>""",
            new Dated(10, DateTime.UnixEpoch, null), new Dated(20, DateTime.UnixEpoch, null));
        var shown = await fixture.CompileAsync("""<TextBlock Text="hidden" MaxWidth="{Binding Size}" />""", new Dated(10, DateTime.UnixEpoch, null));

        var classed = await fixture.PlansLikeAvaloniaAsync(
            """<StackPanel><StackPanel.Styles><Style Selector="TextBlock.gone"><Setter Property="IsVisible" Value="False" /></Style></StackPanel.Styles><TextBlock Text="shown later" Classes.gone="{Binding !Show}" /></StackPanel>""",
            new Secret(false), new Secret(true));

        Assert.DoesNotContain("hidden", EngineFixture.Body(planned, new Dated(10, DateTime.UnixEpoch, null)), StringComparison.Ordinal);
        Assert.Contains("shown later", EngineFixture.Body(classed, new Secret(true)), StringComparison.Ordinal);
        Assert.False(shown.Reusable);
        Assert.Contains("MaxWidth", shown.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-161")]
    public async Task PresentersShowTheirControlsBoundValuesAsync()
    {
        const string Xaml = """
            <m:Captioned Header="{Binding Who}" Content="body">
              <m:Captioned.HeaderTemplate>
                <DataTemplate x:DataType="m:Person"><TextBlock Text="{Binding Name}" FontWeight="Bold" /></DataTemplate>
              </m:Captioned.HeaderTemplate>
            </m:Captioned>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Xaml, new Feeling(Mood.Calm, true, new Person("Ann")), new Feeling(Mood.Busy, false, new Person("Bob")), new Feeling(Mood.Away, true));
        var unknown = await fixture.CompileAsync(Xaml, new Feeling(Mood.Calm, true));

        Assert.Contains(">Bob<", EngineFixture.Body(planned, new Feeling(Mood.Busy, false, new Person("Bob"))), StringComparison.Ordinal);
        Assert.False(unknown.Reusable);
        Assert.Contains("null", unknown.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-81")]
    public async Task NullListsLearnFromTheirDeclaredItemsAsync()
    {
        var planned = await fixture.PlansLikeAvaloniaAsync(
            """
            <ItemsControl ItemsSource="{Binding Tags}">
              <ItemsControl.ItemsPanel><ItemsPanelTemplate><WrapPanel /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
              <ItemsControl.ItemTemplate><DataTemplate><Label Content="{Binding .}" /></DataTemplate></ItemsControl.ItemTemplate>
            </ItemsControl>
            """,
            new Tagged(null), new Tagged(["one", "two"]), new Tagged([]));

        var wrapped = await fixture.PlansLikeAvaloniaAsync(
            """
            <Border DataContext="{Binding Inner}">
              <ItemsControl ItemsSource="{Binding Tags}">
                <ItemsControl.ItemTemplate><DataTemplate><Label Content="{Binding .}" /></DataTemplate></ItemsControl.ItemTemplate>
              </ItemsControl>
            </Border>
            """,
            new Wrapped(null), new Wrapped(new Tagged(["three"])), new Wrapped(new Tagged(null)));

        Assert.Contains(">two</label>", EngineFixture.Body(planned, new Tagged(["one", "two"])), StringComparison.Ordinal);
        Assert.Contains(">three</label>", EngineFixture.Body(wrapped, new Wrapped(new Tagged(["three"]))), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-163")]
    public async Task MultiBindingsOfConstantTemplatedPropertiesAreWrittenAsRenderedAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="HeaderedContentControl.badge">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Background="Red">
                        <Border.IsVisible>
                          <MultiBinding Converter="{x:Static BoolConverters.Or}">
                            <Binding Path="Header" RelativeSource="{RelativeSource TemplatedParent}" Converter="{x:Static ObjectConverters.IsNotNull}" />
                            <Binding Path="Tag" RelativeSource="{RelativeSource TemplatedParent}" />
                          </MultiBinding>
                        </Border.IsVisible>
                        <TextBlock Text="badge" />
                      </Border>
                    </ControlTemplate>
                  </Setter>
                </Style>
              </StackPanel.Styles>
              <m:Captioned Classes="badge" Header="5" />
              <m:Captioned Classes="badge" Tag="{x:False}" />
            </StackPanel>
            """);

        Assert.True(page.Reusable, page.Failure);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(EngineFixture.Body(page), ">badge<"));
    }

    [Fact]
    [Trait("AC", "ENGINE-165")]
    public async Task ItemsThatAreConstantsAreWrittenAsRenderedAsync()
    {
        var planned = await fixture.PlansLikeAvaloniaAsync(
            """
            <StackPanel>
              <ItemsControl ItemsSource="{x:Static m:Swatches.Names}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate><Border ToolTip.Tip="{Binding Converter={x:Static m:TextConverters.Whisper}}"><TextBlock Text="{Binding}" /></Border></DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
              <ItemsControl ItemsSource="{x:Static m:Swatches.Sizes}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate><Border ToolTip.Tip="{Binding}"><TextBlock Text="size" /></Border></DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
              <ItemsControl ItemsSource="{Binding Tags}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate><Border ToolTip.Tip="{Binding Converter={x:Static m:TextConverters.Whisper}}"><TextBlock Text="{Binding}" /></Border></DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """,
            new Tagged(["Green"]), new Tagged(["Gray", "Pink"]));

        Assert.Contains("red...", EngineFixture.Body(planned, new Tagged(["Green"])), StringComparison.Ordinal);
        Assert.Contains("pink...", EngineFixture.Body(planned, new Tagged(["Gray", "Pink"])), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-480")]
    public async Task ContentWrittenInTheXamlIsAConstantOfItsTemplateAsync()
    {
        const string Templates = """<StackPanel.DataTemplates><DataTemplate DataType="Notification"><StackPanel><TextBlock Text="{Binding Title}" /><TextBlock Text="{Binding Message}" /></StackPanel></DataTemplate></StackPanel.DataTemplates>""";
        var planned = await fixture.PlansLikeAvaloniaAsync(
            $$"""
            <StackPanel>{{Templates}}
              <TextBlock Text="{Binding Name}" />
              <ContentControl><Notification Title="Saved" Message="On the server." /></ContentControl>
              <NotificationCard NotificationType="Error"><Notification Title="Not saved" Message="Offline." /></NotificationCard>
            </StackPanel>
            """,
            new Noted("Ada"), new Noted("Grace"));
        var bound = await fixture.CompileAsync($$"""<StackPanel>{{Templates}}<ContentControl Content="{Binding Note}" /></StackPanel>""", new Noted("Ada"));

        var body = EngineFixture.Body(planned, new Noted("Grace"));
        Assert.Contains("Grace", body, StringComparison.Ordinal);
        Assert.Contains("On the server.", body, StringComparison.Ordinal);
        Assert.Contains("Not saved", body, StringComparison.Ordinal);
        Assert.Equal(EngineFixture.Body(await fixture.CompileAsync($$"""<StackPanel>{{Templates}}<ContentControl Content="{Binding Note}" /></StackPanel>""", new Noted("Grace")), new Noted("Grace")), EngineFixture.Body(bound, new Noted("Grace")));
        Assert.Contains("Grace", EngineFixture.Body(bound, new Noted("Grace")), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-483")]
    public async Task TheAppsConvertersWaitForTheEngineAsync()
    {
        var planned = await fixture.PlansLikeAvaloniaAsync("""<TextBlock Text="{Binding Name, Converter={x:Static m:Shouting.Loud}}" />""", new Noted("Ada"));
        Runtime.Slots.PlanConverters.RunWhen(static () => false);
        try
        {
            Assert.Throws<PlanMissException>(() => EngineFixture.Body(planned, new Noted("Grace")));
        }
        finally
        {
            Runtime.Slots.PlanConverters.RunWhen(static () => true);
        }

        Assert.True(Aioros.Avalonia.Hosting.AvaloniaHost.Started);
        Assert.Contains("GRACE", EngineFixture.Body(planned, new Noted("Grace")), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-487")]
    public async Task PlansThatRunTheAppsConvertersStartTheEngineWithTheHostAsync()
    {
        static PlanSlotResolver Read(CompiledPage page)
        {
            var resolver = new PlanSlotResolver(Plans.AdapterFallback.Instance);
            _ = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", page)]).Json, resolver);
            return resolver;
        }

        var converting = Read(await fixture.CompileAsync("""<TextBlock Text="{Binding Name, Converter={x:Static m:Shouting.Loud}}" />""", new Noted("Ada")));
        var plain = Read(await fixture.CompileAsync("""<TextBlock Text="{Binding Name}" />""", new Noted("Ada")));
        var started = new CountedStart(null);
        var idle = new CountedStart(null);
        var failing = new CountedStart(new InvalidOperationException("The engine could not start."));
        var logged = new EventNames();

        await Targets.Ssr.Pages.ConverterEngineStart.BeginAsync(converting, started, logged);
        await Targets.Ssr.Pages.ConverterEngineStart.BeginAsync(plain, idle, logged);
        await Targets.Ssr.Pages.ConverterEngineStart.BeginAsync(converting, failing, logged);

        Assert.True(converting.RunsConverters);
        Assert.False(plain.RunsConverters);
        Assert.Equal((1, 0, 1), (started.Starts, idle.Starts, failing.Starts));
        Assert.Equal(["ConverterEngineStartFailed"], logged.Names);
    }

    [Fact]
    [Trait("AC", "ENGINE-488")]
    public async Task TheEngineRendersAPageThatRunsTheAppsConvertersOnceItHasStartedAsync()
    {
        var shout = await fixture.CompileAsync("""<TextBlock Text="{Binding Name, Converter={x:Static m:Shouting.Loud}}" />""", new Noted("Ada"));
        var plain = await fixture.CompileAsync("""<TextBlock Text="{Binding Name}" />""", new Noted("Ada"));
        var resolver = new PlanSlotResolver(Plans.AdapterFallback.Instance);
        var pages = PlansFile.Read(PlansFile.Write([new PlannedPage("/plain", "light", plain), new PlannedPage("/shout/{id}", "light", shout), new PlannedPage("/shout", "light", shout)]).Json, resolver);
        static PageDefinition Definition(string route) => new(route, "Pages/Page.axaml", _ => null, []);
        var started = new CountedStart(null);
        var rendered = new List<(string Route, bool Started, bool Background)>();
        var logged = new EventNames();

        var chosen = Targets.Ssr.Pages.ConverterEngineStart.FirstConverting(pages, [Definition("/plain"), Definition("/shout/{id}"), Definition("/shout")]);
        await Targets.Ssr.Pages.ConverterEngineStart.BeginAsync(resolver, started, logged, () =>
        {
            rendered.Add((chosen!.Route, started.Started, BackgroundWork.IsRunning));
            return Task.CompletedTask;
        });
        await Targets.Ssr.Pages.ConverterEngineStart.BeginAsync(resolver, new CountedStart(null), logged, static () => Task.FromException(new InvalidOperationException("The page could not be rendered.")));

        var engine = new RenderCount();
        var titled = new PageDefinition("/shout", "Pages/Page.axaml", _ => new Noted("Ada"), []) { Head = new PageHead("Shout") };
        await using var services = new ServiceCollection().BuildServiceProvider();
        await Targets.Ssr.Pages.ConverterEngineStart.RenderAsync(new Targets.Ssr.Pages.PageHandler(engine, new Targets.Ssr.Pages.PlanCache(), new Targets.Ssr.Hosting.SsrOptions()), services, titled, logged, TimeProvider.System, TestContext.Current.CancellationToken);

        Assert.Equal([false, true, true], pages.Select(static page => page.RunsConverters));
        Assert.Equal([("/shout", true, true)], rendered);
        Assert.Equal(["/shout"], engine.Rendered);
        Assert.Equal(["ConverterPageRenderFailed", "ConverterPageRendered"], logged.Names);
    }

    private sealed class RenderCount : IPageEngine
    {
        public List<string> Rendered { get; } = [];

        public ValueTask<CompiledPage> RenderAsync(PageDefinition page, System.Collections.Immutable.ImmutableArray<object?> models, string theme, CancellationToken cancellationToken)
        {
            Rendered.Add(page.Route);
            return ValueTask.FromResult(new CompiledPage(new RenderPlan([], [], []), string.Empty, "#fff", "#000", Reusable: false));
        }

        public ValueTask<PostOutcome> PostAsync(PageDefinition page, System.Collections.Immutable.ImmutableArray<object?> models, System.Collections.Immutable.ImmutableDictionary<string, string> form, System.Collections.Immutable.ImmutableArray<PostedFile> files, string theme, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class CountedStart(Exception? failure) : IEngineStart
    {
        public int Starts { get; private set; }

        public bool Started => Starts > 0;

        public ValueTask StartAsync(CancellationToken cancellationToken)
        {
            Starts++;
            return failure is null ? ValueTask.CompletedTask : ValueTask.FromException(failure);
        }
    }

    private sealed class EventNames : Microsoft.Extensions.Logging.ILogger
    {
        public List<string> Names { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Names.Add(eventId.Name ?? string.Empty);
    }

    [Fact]
    [Trait("AC", "ENGINE-481")]
    public async Task MenuItemsShareTheirSubMenusColumnsInThePlanAsync()
    {
        var planned = await fixture.PlansLikeAvaloniaAsync(
            """
            <Menu>
              <MenuItem Header="_File">
                <MenuItem Header="New" />
                <MenuItem Header="_Open recent"><MenuItem Header="report.md" /></MenuItem>
                <MenuItem Header="Settings" a:Web.Href="/settings" InputGesture="Ctrl+OemComma" />
              </MenuItem>
            </Menu>
            """,
            new Noted("Ada"));

        Assert.Contains("Ctrl+,", EngineFixture.Body(planned, new Noted("Ada")), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-484")]
    public async Task ATabsSelectionLineIsPlacedAsAvaloniaLaysTheTabOutAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(
            """
            <StackPanel>
              <ListBox SelectionMode="Multiple"><ListBoxItem IsSelected="True">Read</ListBoxItem><ListBoxItem>Write</ListBoxItem></ListBox>
              <TabControl SelectedIndex="{Binding Tab}">
                <TabItem Header="Mail"><TextBlock Text="Inbox" /></TabItem>
                <TabItem Header="Files"><TextBlock Text="Documents" /></TabItem>
              </TabControl>
            </StackPanel>
            """,
            new Tabs());

        Assert.Matches("\\.tb[0-9a-f]+::after\\{content:\"\";position:absolute;display:none;left:12px;right:12px;bottom:2px;", page.Css);
    }

    [Fact]
    [Trait("AC", "ENGINE-178")]
    public async Task TemplatesReadingTheirOwnConstantsAreWrittenAsRenderedAsync()
    {
        var planned = await fixture.PlansLikeAvaloniaAsync("""<ColorView Color="#0D6EFD" />""", new Gauged(1));

        Assert.Contains("<input", EngineFixture.Body(planned, new Gauged(1)), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-179")]
    public async Task StyleBindingsToConstantElementsAreConstantsAsync()
    {
        const string Body = """
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="ColorView"><Setter Property="IsAlphaVisible" Value="{Binding #alpha.IsChecked}" /></Style>
              </StackPanel.Styles>
              <CheckBox Name="alpha" IsChecked="False" />
              <ColorView Color="#0D6EFD" />
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Secret(false));
        var bound = await fixture.CompileAsync(Body.Replace("IsChecked=\"False\"", "IsChecked=\"{Binding Show}\"", StringComparison.Ordinal), new Secret(false));

        Assert.True(planned.Reusable, planned.Failure);
        Assert.False(bound.Reusable);
    }

    [Fact]
    [Trait("AC", "ENGINE-552")]
    public async Task AStylesSetterBoundToTheModelIsFollowedByThePlanAsync()
    {
        const string Text = """
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="TextBlock.n"><Setter Property="Text" Value="{Binding Name}" /><Setter Property="Foreground" Value="{Binding Tint}" /><Setter Property="Width" Value="{Binding Level}" /></Style>
              </StackPanel.Styles>
              <TextBlock Classes="n" HorizontalAlignment="Left" />
            </StackPanel>
            """;
        const string Shown = """<StackPanel><StackPanel.Styles><Style Selector="Border.n"><Setter Property="IsVisible" Value="{Binding Shown}" /></Style></StackPanel.Styles><Border Classes="n"><TextBlock Text="inside" /></Border></StackPanel>""";
        var other = new Crew { Name = "Linus", Tint = global::Avalonia.Media.Brushes.Blue, Level = 70, Shown = false };
        var text = await fixture.PlansLikeAvaloniaAsync(Text, new Crew(), other);
        var shown = await fixture.PlansLikeAvaloniaAsync(Shown, new Crew(), other);
        var hidden = await fixture.PlansLikeAvaloniaAsync(Shown, other, new Crew());
        var tagged = await fixture.CompileAsync("""<StackPanel><StackPanel.Styles><Style Selector="Button"><Setter Property="Tag" Value="{Binding Name}" /></Style></StackPanel.Styles><Button Content="b" /></StackPanel>""", new Crew());

        Assert.Contains(">Linus<", EngineFixture.Body(text, other), StringComparison.Ordinal);
        Assert.Contains("width:70px", EngineFixture.Body(text, other), StringComparison.Ordinal);
        Assert.Contains("color:#0000ff", EngineFixture.Body(text, other), StringComparison.Ordinal);
        Assert.DoesNotContain(">inside<", EngineFixture.Body(shown, other), StringComparison.Ordinal);
        Assert.Contains(">inside<", EngineFixture.Body(hidden, new Crew()), StringComparison.Ordinal);
        Assert.False(tagged.Reusable);
        Assert.Contains("Button.Tag is bound, and the plan does not follow it", tagged.Failure, StringComparison.Ordinal);
    }
}

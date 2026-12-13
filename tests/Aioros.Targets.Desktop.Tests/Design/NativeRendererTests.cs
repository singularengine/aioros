using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Aioros.Pages;
using Aioros.Runtime.Design;
using Aioros.Targets.Desktop.Design;
using Aioros.Targets.Desktop.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aioros.Targets.Desktop.Tests.Design;

public sealed class NativeRendererTests(DesktopFixture fixture)
{
    private static (FrameRead Read, FrameInfo Frame) Latest(NativeRenderer renderer, string view)
    {
        using var reader = FrameRingReader.Open(renderer.RingOf(view)!);
        var copy = new byte[16 * 1024 * 1024];
        var read = reader.Read(copy, out var frame);
        return (read, frame);
    }

    [Fact]
    [Trait("AC", "RENDERER-07")]
    public async Task EachViewHasItsOwnWindowAndNavigatorAsync()
    {
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null), RendererHarness.Page("/b", "Pages/b/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Text("page a"));
        await harness.WriteAsync("Pages/b/Page.axaml", RendererHarness.Text("page b"));

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            var opened = (await renderer.OpenAsync(new ViewRequest("one", "/a", 320, 200)), await renderer.OpenAsync(new ViewRequest("two", "/b", 400, 300)));
            var one = renderer.WindowOf("one")!;
            var two = renderer.WindowOf("two")!;
            var before = (One: RendererHarness.Texts(one), Two: RendererHarness.Texts(two), Sizes: (one.Width, one.Height, two.Width, two.Height), Same: ReferenceEquals(one, two));
            var frames = (Latest(renderer, "one"), Latest(renderer, "two"));
            await renderer.NavigateAsync("one", "/b");
            return (opened, before, frames, After: (RendererHarness.Texts(one), RendererHarness.Texts(two)));
        });

        Assert.False(result.opened.Item1.Refused || result.opened.Item2.Refused);
        Assert.Equal(["page a"], result.before.One);
        Assert.Equal(["page b"], result.before.Two);
        Assert.Equal(((320d, 200d, 400d, 300d), false), (result.before.Sizes, result.before.Same));
        Assert.Equal((FrameRead.Read, 320, 200), (result.frames.Item1.Read, result.frames.Item1.Frame.Width, result.frames.Item1.Frame.Height));
        Assert.Equal((FrameRead.Read, 400, 300), (result.frames.Item2.Read, result.frames.Item2.Frame.Width, result.frames.Item2.Frame.Height));
        Assert.Equal(["page b"], result.After.Item1);
        Assert.Equal(["page b"], result.After.Item2);
    }

    [Fact]
    [Trait("AC", "RENDERER-08")]
    public async Task AViewWritesFramesOnlyWhileItIsAwakeAsync()
    {
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Head + "><TextBlock Name=\"Label\" Text=\"before\" /></UserControl>");

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            var written = new List<long>();
            renderer.FrameWritten += (_, frame) => written.Add(frame.Sequence);
            await renderer.OpenAsync(new ViewRequest("one", "/a", 200, 100));
            var opened = written.Count;
            var ticks = harness.Ticks;
            var idle = await renderer.WakeAsync("one");
            var afterIdle = written.Count;
            var idleTicks = harness.Ticks - ticks;
            renderer.WindowOf("one")!.GetVisualDescendants().OfType<TextBlock>().First(static text => text.Name == "Label").Text = "after";
            ticks = harness.Ticks;
            var changed = await renderer.WakeAsync("one");
            return (opened, idle, afterIdle, idleTicks, changed, ChangedTicks: harness.Ticks - ticks, Total: written.Count, Sequences: written.ToList());
        });

        Assert.True(result.opened >= 1);
        Assert.Equal((0, result.opened, SettledFrames.Stable), (result.idle, result.afterIdle, result.idleTicks));
        Assert.Equal((1, SettledFrames.Stable + 1), (result.changed, result.ChangedTicks));
        Assert.Equal(result.opened + 1, result.Total);
        Assert.Equal(Enumerable.Range(1, result.Total).Select(static value => (long)value), result.Sequences);
    }

    [Fact]
    [Trait("AC", "RENDERER-09")]
    public async Task TheThemeIsTheViewsWindowsOwnAsync()
    {
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Text("themed"));

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            var application = Application.Current!.RequestedThemeVariant;
            await renderer.OpenAsync(new ViewRequest("dark", "/a", 200, 100, Theme: "light"));
            await renderer.OpenAsync(new ViewRequest("light", "/a", 200, 100, Theme: "light"));
            var switched = renderer.Theme("dark", "dark");
            return (switched, Dark: renderer.WindowOf("dark")!.ActualThemeVariant, Light: renderer.WindowOf("light")!.ActualThemeVariant, Application: Application.Current.RequestedThemeVariant, Before: application);
        });

        Assert.False(result.switched.Refused);
        Assert.Equal((ThemeVariant.Dark, ThemeVariant.Light), (result.Dark, result.Light));
        Assert.Equal(result.Before, result.Application);
    }

    [Fact]
    [Trait("AC", "RENDERER-10")]
    public async Task InputReachesTheViewsPageAsync()
    {
        var models = new List<Counter>();
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/count", "Pages/count/Page.axaml", _ =>
        {
            var model = new Counter();
            models.Add(model);
            return model;
        })]);
        await harness.WriteAsync("Pages/count/Page.axaml", RendererHarness.Head + " x:DataType=\"m:Counter\"><StackPanel><Button Name=\"Go\" Content=\"go\" Command=\"{Binding Count}\" /><TextBox Name=\"Field\" Width=\"120\" /></StackPanel></UserControl>");

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            await renderer.OpenAsync(new ViewRequest("one", "/count", 300, 200));
            await renderer.OpenAsync(new ViewRequest("two", "/count", 300, 200));
            var window = renderer.WindowOf("one")!;
            DesktopFixture.Settle(window);
            Point Center(string name)
            {
                var control = window.GetVisualDescendants().OfType<Control>().First(control => control.Name == name);
                return control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
            }

            var frames = 0;
            renderer.FrameWritten += (_, frame) => frames += frame.View == "one" ? 1 : 0;
            var go = Center("Go");
            await renderer.InputAsync("one", new ViewInput("click", go.X, go.Y));
            var field = Center("Field");
            await renderer.InputAsync("one", new ViewInput("click", field.X, field.Y));
            var typed = await renderer.InputAsync("one", new ViewInput("text", Text: "hi"));
            var text = (window.GetVisualDescendants().OfType<TextBox>().First().Text, renderer.WindowOf("two")!.GetVisualDescendants().OfType<TextBox>().First().Text);
            return (typed, Clicks: models.Select(static model => model.Clicks).ToList(), text, frames);
        });

        Assert.False(result.typed.Refused);
        Assert.Equal([1, 0], result.Clicks);
        Assert.Equal(("hi", (string?)null), (result.text.Item1, result.text.Item2));
        Assert.True(result.frames >= 1);
    }

    [Fact]
    [Trait("AC", "RENDERER-11")]
    public async Task APushedSourceIsShownInEveryViewWithoutAnOverlayAsync()
    {
        const string Source = "Pages/a/Page.axaml";
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", Source, _ => null)]);
        await harness.WriteAsync(Source, RendererHarness.Text("saved"));

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            await renderer.OpenAsync(new ViewRequest("one", "/a", 200, 100));
            await renderer.OpenAsync(new ViewRequest("two", "/a", 200, 100));
            var shown = await renderer.ShowAsync(Source, RendererHarness.Text("pushed"));
            var afterShow = (RendererHarness.Texts(renderer.WindowOf("one")!), RendererHarness.Texts(renderer.WindowOf("two")!));
            var broken = await renderer.ShowAsync(Source, RendererHarness.Head + ">\n  <TextBlock Text=\"broken\"\n</UserControl>");
            var afterBroken = (RendererHarness.Texts(renderer.WindowOf("one")!), RendererHarness.Texts(renderer.WindowOf("two")!));
            var overlays = renderer.Views.Sum(view => OverlayLayer.GetOverlayLayer(renderer.WindowOf(view)!)?.Children.Count ?? 0);
            var reverted = await renderer.RevertAsync(Source);
            return (shown, afterShow, broken, afterBroken, overlays, reverted, Reverted: RendererHarness.Texts(renderer.WindowOf("one")!));
        });

        Assert.Equal(RendererAnswer.Ok, result.shown);
        Assert.Equal(["pushed", "pushed"], result.afterShow.Item1.Concat(result.afterShow.Item2));
        Assert.Null(result.broken.Refusal);
        Assert.NotNull(result.broken.Message);
        Assert.Equal(3, result.broken.Line);
        Assert.NotNull(result.broken.Column);
        Assert.Equal(["pushed", "pushed"], result.afterBroken.Item1.Concat(result.afterBroken.Item2));
        Assert.Equal(0, result.overlays);
        Assert.Equal(RendererAnswer.Ok, result.reverted);
        Assert.Equal(["saved"], result.Reverted);
    }

    [Fact]
    [Trait("AC", "RENDERER-35")]
    public async Task APushBuildsThePushedPageOnceInTheViewThatShowsItAsync()
    {
        const string Source = "Pages/a/Page.axaml";
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", Source, _ => null)]);
        await harness.WriteAsync(Source, RendererHarness.Text("saved"));
        var tag = "renderer-35-" + Guid.NewGuid().ToString("N");

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            await renderer.OpenAsync(new ViewRequest("one", "/a", 200, 100));
            var shown = await renderer.ShowAsync(Source, RendererHarness.Head + "><StackPanel><TextBlock Text=\"pushed\" /><m:Joins Tag=\"" + tag + "\" /></StackPanel></UserControl>");
            var joins = Joins.Tagged(tag);
            var window = renderer.WindowOf("one")!;
            return (shown, Texts: RendererHarness.Texts(window), Joined: joins?.Joined, InView: joins is not null && TopLevel.GetTopLevel(joins) == window);
        });

        Assert.Equal(RendererAnswer.Ok, result.shown);
        Assert.Equal(["pushed"], result.Texts);
        Assert.Equal((1, true), (result.Joined, result.InView));
    }

    [Fact]
    [Trait("AC", "RENDERER-33")]
    public async Task APushedTextThatFailsInTheViewLeavesItOnTheLastTextThatLoadedAsync()
    {
        const string Source = "Pages/a/Page.axaml";
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", Source, _ => null)]);
        await harness.WriteAsync(Source, RendererHarness.Text("saved"));

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            await renderer.OpenAsync(new ViewRequest("one", "/a", 200, 100));
            await renderer.ShowAsync(Source, RendererHarness.Text("pushed"));
            var failed = await renderer.ShowAsync(Source, RendererHarness.Head + "><StackPanel><TextBlock Text=\"failing\" /><m:Throws /></StackPanel></UserControl>");
            var window = renderer.WindowOf("one")!;
            var overlays = OverlayLayer.GetOverlayLayer(window)?.Children.Count ?? 0;
            var texts = RendererHarness.Texts(window);
            var again = await renderer.ShowAsync(Source, RendererHarness.Text("again"));
            return (failed, Texts: texts, overlays, again, Again: RendererHarness.Texts(window));
        });

        Assert.Null(result.failed.Refusal);
        Assert.Equal("Throws was measured.", result.failed.Message);
        Assert.Equal(["pushed"], result.Texts);
        Assert.Equal(0, result.overlays);
        Assert.Equal(RendererAnswer.Ok, result.again);
        Assert.Equal(["again"], result.Again);
    }

    [Fact]
    [Trait("AC", "RENDERER-34")]
    public async Task ACaptureIsCompressedForSpeedAsync()
    {
        const string Source = "Pages/a/Page.axaml";
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", Source, _ => null)]);
        await harness.WriteAsync(Source, RendererHarness.Text("captured"));

        var png = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            await renderer.OpenAsync(new ViewRequest("one", "/a", 200, 100));
            return renderer.Capture("one")!;
        });

        var size = (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
        var data = png.AsSpan(png.AsSpan().IndexOf("IDAT"u8) + 4);
        Assert.Equal((200, 100), size);
        Assert.Equal(0x78, data[0]);
        Assert.Equal(0, data[1] >> 6);
    }

    [Fact]
    [Trait("AC", "RENDERER-12")]
    public async Task AClosedViewRefusesCommandsAndStopsItsFramesAsync()
    {
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Head + "><TextBlock Name=\"Label\" Text=\"0\" /></UserControl>");

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            await renderer.OpenAsync(new ViewRequest("one", "/a", 200, 100));
            var ring = renderer.RingOf("one")!;
            var window = renderer.WindowOf("one")!;
            var label = window.GetVisualDescendants().OfType<TextBlock>().First(static text => text.Name == "Label");
            var afterClose = 0;
            var closed = false;
            var count = 0;
            renderer.FrameWritten += (_, _) => afterClose += closed ? 1 : 0;
            harness.OnTick = () => label.Text = (++count).ToString(CultureInfo.InvariantCulture);
            var waking = renderer.WakeAsync("one");
            var close = renderer.Close("one");
            closed = true;
            await waking;
            harness.OnTick = null;
            var input = await renderer.InputAsync("one", new ViewInput("click", 1, 1));
            return (close, afterClose, Open: window.IsVisible, RingLeft: File.Exists(ring), input, renderer.Views.Count);
        });

        Assert.Equal(RendererAnswer.Ok, result.close);
        Assert.Equal((0, false, false), (result.afterClose, result.Open, result.RingLeft));
        Assert.Equal("unknown-view", result.input.Refusal);
        Assert.Equal(0, result.Count);
    }

    [Fact]
    [Trait("AC", "RENDERER-20")]
    public async Task OpeningAndPushingAnswerOnAPageThatNeverSettlesAsync()
    {
        const string Source = "Pages/a/Page.axaml";
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", Source, _ => null)]);
        await harness.WriteAsync(Source, RendererHarness.Head + "><StackPanel><TextBlock Name=\"Label\" Text=\"0\" /><TextBlock Text=\"saved\" /></StackPanel></UserControl>");

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            var count = 0;
            var changing = true;
            harness.OnTick = () =>
            {
                if (changing && renderer.WindowOf("one")?.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(static text => text.Name == "Label") is { } label)
                {
                    label.Text = (++count).ToString(CultureInfo.InvariantCulture);
                }
            };
            var written = 0;
            var answeredAt = -1;
            renderer.FrameWritten += (_, _) =>
            {
                written++;
                if (answeredAt >= 0 && written - answeredAt >= 20)
                {
                    changing = false;
                }
            };
            var ticks = harness.Ticks;
            await renderer.OpenAsync(new ViewRequest("one", "/a", 200, 100));
            var opened = harness.Ticks - ticks;
            ticks = harness.Ticks;
            var shown = await renderer.ShowAsync(Source, RendererHarness.Head + "><StackPanel><TextBlock Name=\"Label\" Text=\"0\" /><TextBlock Text=\"pushed\" /></StackPanel></UserControl>");
            var answered = (Ticks: harness.Ticks - ticks, Texts: RendererHarness.Texts(renderer.WindowOf("one")!));
            answeredAt = written;
            var wake = await renderer.WakeAsync("one");
            harness.OnTick = null;
            return (opened, shown, answered, After: written - answeredAt, wake, changing);
        });

        Assert.Equal(RendererAnswer.Ok, result.shown);
        Assert.Equal((SettledFrames.Stable + 1, SettledFrames.Stable + 1), (result.opened, result.answered.Ticks));
        Assert.Contains("pushed", result.answered.Texts);
        Assert.Equal((20, false), (result.After, result.changing));
        Assert.True(result.wake > 20, $"{result.wake} frames in the wake");
    }

    [Fact]
    [Trait("AC", "RENDERER-22")]
    [SuppressMessage("Performance", "S1215", Justification = "Whether the replaced controls can be collected is what the criterion checks, so the test collects.")]
    public async Task APushedPageReleasesThePageItReplacedAsync()
    {
        const string Source = "Pages/a/Page.axaml";
        var page = new PageDefinition("/a", Source, static _ => null, [new LayoutDefinition("Pages/a/Layout.axaml", static _ => null)]);
        await using var harness = new RendererHarness(fixture, [page]);
        await harness.WriteAsync("Pages/a/Layout.axaml", RendererHarness.Head + " xmlns:a=\"https://aioros.dev\"><StackPanel><a:Outlet /></StackPanel></UserControl>");
        await harness.WriteAsync(Source, Boxed("text 0"));

        var replaced = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            var shell = new Style(static selector => selector.Class("shell").Descendant().Is<Control>())
            {
                Setters = { new Setter(Control.TagProperty, "shell") },
            };
            Application.Current!.Styles.Add(shell);
            await renderer.OpenAsync(new ViewRequest("one", "/a", 200, 100));
            var built = new List<WeakReference>();
            for (var push = 1; push <= 3; push++)
            {
                built.AddRange(Built(renderer.WindowOf("one")!));
                await renderer.ShowAsync(Source, Boxed("text " + push.ToString(CultureInfo.InvariantCulture)));
            }

            var shown = RendererHarness.Texts(renderer.WindowOf("one")!);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            return (built, Shown: shown, Shell: shell);
        });
        try
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.Equal(["text 3"], replaced.Shown);
            Assert.NotEmpty(replaced.built);
            Assert.DoesNotContain(replaced.built, static control => control.IsAlive);
        }
        finally
        {
            await fixture.OnUiAsync(() =>
            {
                return Task.FromResult(Application.Current!.Styles.Remove(replaced.Shell));
            });
        }
    }

    private static string Boxed(string text) => RendererHarness.Head + "><Viewbox><TextBlock Text=\"" + text + "\" /></Viewbox></UserControl>";

    private static IEnumerable<WeakReference> Built(Window window) =>
        [.. window.GetVisualDescendants().OfType<TextBlock>().Where(static text => text.Text?.StartsWith("text ", StringComparison.Ordinal) == true).Select(static text => new WeakReference(text))];

    [Fact]
    [Trait("AC", "RENDERER-13")]
    public async Task TheDefaultScenariosDataComesBeforeThePagesServicesAsync()
    {
        var runs = new List<string>();
        LoaderDefinition Loader(string slot) => new(
            (_, _, _) =>
            {
                runs.Add(slot);
                return ValueTask.FromResult(new LoaderOutcome(new Titled("loaded " + slot)));
            },
            static (_, data) => data)
        {
            Read = static json => new Titled(json.GetProperty("title").GetString()!),
        };

        var page = new PageDefinition("/s", "Pages/s/Page.axaml", static _ => null, [new LayoutDefinition("Pages/s/Layout.axaml", static _ => null) { Loader = Loader("layout") }]) { Loader = Loader("page") };
        await using var harness = new RendererHarness(fixture, [page]);
        await harness.WriteAsync("Pages/s/Layout.axaml", RendererHarness.Head + " xmlns:a=\"https://aioros.dev\" x:DataType=\"m:Titled\"><StackPanel><TextBlock Text=\"{Binding Title}\" /><a:Outlet /></StackPanel></UserControl>");
        await harness.WriteAsync("Pages/s/Page.axaml", RendererHarness.Head + " x:DataType=\"m:Titled\"><TextBlock Text=\"{Binding Title}\" /></UserControl>");
        await harness.WriteFileAsync("Pages/s/Page.scenarios.json", """{ "scenarios": { "default": { "page": { "title": "from the scenario" } } } }""");

        var result = await fixture.OnUiAsync(async () =>
        {
            var opened = await harness.Renderer.OpenAsync(new ViewRequest("one", "/s", 300, 200, Scenario: "default"));
            return (opened, Texts: RendererHarness.Texts(harness.Renderer.WindowOf("one")!));
        });

        Assert.False(result.opened.Refused);
        Assert.Contains("from the scenario", result.Texts);
        Assert.Contains("loaded layout", result.Texts);
        Assert.Equal(["layout"], runs);
    }

    [Fact]
    [Trait("AC", "CONTRACT-16")]
    public async Task TheNativeRendererFillsAContractPageFromItsScenariosMockAsync()
    {
        var runs = 0;
        var loader = new LoaderDefinition((_, _, _) =>
        {
            runs++;
            return ValueTask.FromResult(new LoaderOutcome(new Titled("loaded")));
        }, static (_, data) => data);
        var page = new PageDefinition("/c", "Pages/c/Page.axaml", static _ => null, [])
        {
            Loader = loader,
            Design = new PageDesign("App.ITitled", static json => new Titled("mock " + json.GetProperty("title").GetString())),
        };
        await using var harness = new RendererHarness(fixture, [page]);
        await harness.WriteAsync("Pages/c/Page.axaml", RendererHarness.Head + " x:DataType=\"m:Titled\"><TextBlock Text=\"{Binding Title}\" /></UserControl>");
        await harness.WriteFileAsync("Pages/c/Page.scenarios.json", """{ "scenarios": { "default": { "page": { "title": "from the scenario" } } } }""");

        var result = await fixture.OnUiAsync(async () =>
        {
            var opened = await harness.Renderer.OpenAsync(new ViewRequest("one", "/c", 300, 200, Scenario: "default"));
            return (opened, Texts: RendererHarness.Texts(harness.Renderer.WindowOf("one")!));
        });

        Assert.False(result.opened.Refused);
        Assert.Equal(["mock from the scenario"], result.Texts);
        Assert.Equal(0, runs);
    }

    [Fact]
    [Trait("AC", "RENDERER-19")]
    public async Task AViewOpenedWithADesignUserLoadsItsPageAsThatUserAsync()
    {
        var users = new List<System.Security.Claims.ClaimsPrincipal>();
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => new UserReader(users)), RendererHarness.Page("/b", "Pages/b/Page.axaml", _ => new UserReader(users))]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Text("page a"));
        await harness.WriteAsync("Pages/b/Page.axaml", RendererHarness.Text("page b"));

        await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            await renderer.OpenAsync(new ViewRequest("designed", "/a", 320, 200, User: "ada; editor"));
            await renderer.NavigateAsync("designed", "/b");
            await renderer.OpenAsync(new ViewRequest("plain", "/a", 320, 200));
            return true;
        });

        Assert.Equal(3, users.Count);
        Assert.All(users[..2], static user => Assert.Equal(("ada", true, true), (user.Identity?.Name, user.Identity?.IsAuthenticated, user.IsInRole("editor"))));
        Assert.NotEqual(true, users[2].Identity?.IsAuthenticated);
    }

    private sealed class UserReader(List<System.Security.Claims.ClaimsPrincipal> users) : IPageModel
    {
        public ValueTask LoadAsync(PageRequest request, CancellationToken cancellationToken)
        {
            users.Add(request.User);
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    [Trait("AC", "RENDERER-14")]
    public async Task AnUnknownScenarioIsRefusedAsync()
    {
        var runs = 0;
        var loader = new LoaderDefinition((_, _, _) =>
        {
            runs++;
            return ValueTask.FromResult(new LoaderOutcome(new Titled("loaded")));
        }, static (_, data) => data) { Read = static json => new Titled(json.GetProperty("title").GetString()!) };
        PageDefinition Page(string route, string source) => new(route, source, static _ => null, []) { Loader = loader };
        await using var harness = new RendererHarness(fixture, [Page("/s", "Pages/s/Page.axaml"), Page("/plain", "Pages/plain/Page.axaml")]);
        await harness.WriteAsync("Pages/s/Page.axaml", RendererHarness.Head + " x:DataType=\"m:Titled\"><TextBlock Text=\"{Binding Title}\" /></UserControl>");
        await harness.WriteAsync("Pages/plain/Page.axaml", RendererHarness.Head + " x:DataType=\"m:Titled\"><TextBlock Text=\"{Binding Title}\" /></UserControl>");
        await harness.WriteFileAsync("Pages/s/Page.scenarios.json", """{ "scenarios": { "default": { "page": { "title": "x" } } } }""");

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            var named = await renderer.OpenAsync(new ViewRequest("one", "/s", 200, 100, Scenario: "empty"));
            var unfiled = await renderer.OpenAsync(new ViewRequest("two", "/plain", 200, 100, Scenario: "empty"));
            var views = renderer.Views.Count;
            var fallback = await renderer.OpenAsync(new ViewRequest("three", "/plain", 200, 100, Scenario: "default"));
            return (named, unfiled, views, fallback, Texts: RendererHarness.Texts(renderer.WindowOf("three")!));
        });

        Assert.Equal(("unknown-scenario", "unknown-scenario"), (result.named.Refusal, result.unfiled.Refusal));
        Assert.Equal(0, result.views);
        Assert.False(result.fallback.Refused);
        Assert.Equal(["loaded"], result.Texts);
        Assert.Equal(1, runs);
    }

    [Fact]
    [Trait("AC", "CONTRACT-24")]
    public async Task TheNativeRendererRefusesAMockSourceNoSlotCanTakeAsync()
    {
        await using var harness = new RendererHarness(fixture, [new PageDefinition("/n", "Pages/n/Page.axaml", static _ => new Titled("real"), [])]);
        await harness.WriteAsync("Pages/n/Page.axaml", RendererHarness.Head + " x:DataType=\"m:Titled\"><TextBlock Text=\"{Binding Title}\" /></UserControl>");
        await harness.WriteFileAsync("Pages/n/Page.scenarios.json", """{ "scenarios": { "default": { "page": { "title": "x" } } } }""");

        var (opened, views) = await fixture.OnUiAsync(async () => (await harness.Renderer.OpenAsync(new ViewRequest("n", "/n", 200, 100, Source: "mock:default")), harness.Renderer.Views.Count));

        Assert.Equal("no-mock", opened.Refusal);
        Assert.Contains("'Pages/n/Page.axaml'", opened.Message, StringComparison.Ordinal);
        Assert.Contains("page", opened.Message, StringComparison.Ordinal);
        Assert.Equal(0, views);
    }

    private static PageDefinition SourcedPage(Func<int> run) => new("/c", "Pages/c/Page.axaml", static _ => null, [])
    {
        Loader = new LoaderDefinition((_, _, _) => ValueTask.FromResult(new LoaderOutcome(new Titled("real " + run()))), static (_, data) => data),
        Design = new PageDesign("App.ITitled", static json => new Titled("mock " + json.GetProperty("title").GetString()))
        {
            Fakes = ImmutableDictionary<string, Func<IServiceProvider, object?>>.Empty.Add("EmptyFake", static _ => new Titled("fake")),
        },
    };

    private static async Task<RendererHarness> SourcedAsync(DesktopFixture fixture, Func<int> run)
    {
        var harness = new RendererHarness(fixture, [SourcedPage(run)]);
        await harness.WriteAsync("Pages/c/Page.axaml", RendererHarness.Head + " x:DataType=\"m:Titled\"><TextBlock Text=\"{Binding Title}\" /></UserControl>");
        await harness.WriteFileAsync("Pages/c/Page.scenarios.json", """{ "scenarios": { "empty": { "page": { "title": "empty" } } } }""");
        return harness;
    }

    [Fact]
    [Trait("AC", "RENDERER-23")]
    public async Task AViewOpensOnTheDesignDataSourceTheWebTargetTakesAsync()
    {
        var runs = 0;
        await using var harness = await SourcedAsync(fixture, () => ++runs);

        var shown = await fixture.OnUiAsync(async () =>
        {
            var texts = new List<IReadOnlyList<string>>();
            foreach (var request in new[]
            {
                new ViewRequest("mock", "/c", 300, 200, Source: "mock:empty"),
                new ViewRequest("fake", "/c", 300, 200, Source: "fake:EmptyFake"),
                new ViewRequest("real", "/c", 300, 200, Source: "real"),
                new ViewRequest("scenario", "/c", 300, 200, Scenario: "empty"),
            })
            {
                var opened = await harness.Renderer.OpenAsync(request);
                Assert.False(opened.Refused, opened.Message);
                texts.Add(RendererHarness.Texts(harness.Renderer.WindowOf(request.Id)!));
            }

            return texts;
        });

        Assert.Equal([["mock empty"], ["fake"], ["real 1"], ["mock empty"]], shown);
        Assert.Equal(1, runs);
    }

    [Fact]
    [Trait("AC", "RENDERER-24")]
    public async Task AnUnknownDesignDataSourceIsRefusedWithTheWebTargetsCodesAsync()
    {
        await using var harness = await SourcedAsync(fixture, static () => 0);

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            var fake = await renderer.OpenAsync(new ViewRequest("one", "/c", 200, 100, Source: "fake:Missing"));
            var mock = await renderer.OpenAsync(new ViewRequest("two", "/c", 200, 100, Source: "mock:crowded"));
            var live = await renderer.OpenAsync(new ViewRequest("three", "/c", 200, 100, Source: "live"));
            return (fake, mock, live, Views: renderer.Views.Count);
        });

        Assert.Equal(("unknown-fake", "unknown-scenario", "unknown-source"), (result.fake.Refusal, result.mock.Refusal, result.live.Refusal));
        Assert.Contains("EmptyFake", result.fake.Message, StringComparison.Ordinal);
        Assert.Contains("crowded", result.mock.Message, StringComparison.Ordinal);
        Assert.Equal(0, result.Views);
    }
}

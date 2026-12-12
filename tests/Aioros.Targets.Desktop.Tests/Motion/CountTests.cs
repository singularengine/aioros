using System.Globalization;
using Aioros.Avalonia.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Aioros.Targets.Desktop.Tests.Motion;

public sealed class CountTests(DesktopFixture fixture)
{
    private const string Source = "Pages/counts/Page.axaml";

    private const string Xaml = """
        <UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:a="https://aioros.dev" xmlns:m="using:Aioros.Targets.Desktop.Tests.Navigation" x:DataType="m:Reloaded">
          <TextBlock Name="Figure" Text="85,620" a:Web.CountUp="0.2" />
        </UserControl>
        """;

    [Fact]
    [Trait("AC", "DESKTOP-102")]
    public async Task NumbersCountUpToTheirTextAsync()
    {
        var page = DesktopFixture.Page("/counts", Source, _ => new Reloaded());
        var sources = new XamlSources(typeof(DesktopFixture).Assembly);
        sources.Override(Source, Xaml);
        var time = new FakeTimeProvider();
        await using var services = new ServiceCollection().AddSingleton<TimeProvider>(time).BuildServiceProvider();

        var result = await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(services: services, pages: [page], sources: sources);
            await navigator.NavigateAsync("/counts");
            DesktopFixture.Settle(window);
            var text = window.GetVisualDescendants().OfType<TextBlock>().First(control => control.Name == "Figure");
            var still = new List<string>();
            for (var frame = 0; frame < 5; frame++)
            {
                still.Add(Draw(text));
            }

            var moving = new List<string>();
            for (var frame = 0; frame < 100 && text.Text != "85,620"; frame++)
            {
                time.Advance(TimeSpan.FromMilliseconds(16));
                moving.Add(Draw(text));
            }

            window.Close();
            return (still, moving, final: text.Text);
        });

        Assert.All(result.still, value => Assert.Equal("0", value));
        Assert.Equal(13, result.moving.Count);
        var steps = result.moving.SkipLast(1).ToList();
        Assert.All(steps, value => Assert.Matches(@"^\d{1,3}(,\d{3})?$", value));
        Assert.All(steps, value => Assert.True(int.Parse(value.Replace(",", string.Empty, StringComparison.Ordinal), CultureInfo.InvariantCulture) < 85_620, value));
        Assert.Equal("85,620", result.final);
    }

    private static string Draw(TextBlock text)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        return text.Text ?? string.Empty;
    }
}

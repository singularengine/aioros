using System.Globalization;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class ColorViewTests(EngineFixture fixture)
{
    private const string Body = """
        <ColorView Width="300" Height="420" HorizontalAlignment="Left" VerticalAlignment="Top" Color="{Binding Color}" ColorSpectrumShape="Ring"
                   IsAlphaVisible="False" IsColorModelVisible="False" IsAccentColorsVisible="False" IsColorPaletteVisible="False" />
        """;

    [Fact]
    [Trait("AC", "TEXT-177")]
    public async Task AColorViewIsDrawnAndPicksAsAvaloniasDoesAsync()
    {
        var page = await fixture.CompileAsync(Body, new Tinted());
        var html = EngineFixture.Body(page, new Tinted());
        var desktop = await fixture.Host.InvokeAsync(LaidAsync, TestContext.Current.CancellationToken);
        var web = await BrowserLayout.EvaluateAsync(page, html, 400, 500, """
            () => {
              const shown = [...document.querySelectorAll('[role=tab]')].filter(t => t.getClientRects().length), tabs = shown.map(t => Math.round(t.getBoundingClientRect().width));
              const centred = shown.map(t => { const r = t.getBoundingClientRect(), i = t.querySelector('svg').getBoundingClientRect(); return Math.round(i.x + i.width / 2 - r.x - r.width / 2); }).join('/');
              const spectrum = document.querySelector('[data-aioros-events="p"]'), surface = spectrum.firstElementChild.getBoundingClientRect(), ring = spectrum.firstElementChild.firstElementChild.getBoundingClientRect();
              const slider = document.querySelector('[aria-label="Third Component"]'), box = slider.getBoundingClientRect(), track = slider.children[0], thumb = slider.children[1].getBoundingClientRect(), input = slider.querySelector('input[type=range]');
              return [tabs.length, tabs.join('/'), ((ring.x + ring.width / 2 - surface.x) / surface.width).toFixed(3), ((ring.y + ring.height / 2 - surface.y) / surface.height).toFixed(3),
                getComputedStyle(track).backgroundImage, Math.round(track.getBoundingClientRect().height - box.height), (thumb.y - box.y).toFixed(1), getComputedStyle(input).opacity, getComputedStyle(input).writingMode, centred].join('|');
            }
            """);
        var token = Regex.Match(html, "data-aioros-events=\"p\" data-aioros-event=\"([^\"]+)\"").Groups[1].Value;
        var picked = new Tinted();
        await fixture.PostAsync(Body, picked, ("_evt", token + "|p|131,196.5,0,m,262,262"));

        var parts = web.Split('|');
        Assert.Equal("2", parts[0]);
        Assert.Equal(parts[1].Split('/')[0], parts[1].Split('/')[1]);
        Assert.InRange(double.Parse(parts[2], CultureInfo.InvariantCulture), desktop.RingX - 0.01, desktop.RingX + 0.01);
        Assert.InRange(double.Parse(parts[3], CultureInfo.InvariantCulture), desktop.RingY - 0.01, desktop.RingY + 0.01);
        Assert.Equal("linear-gradient(to top, rgb(0, 0, 0), rgb(255, 128, 0))", parts[4]);
        Assert.Equal("0", parts[5]);
        Assert.InRange(double.Parse(parts[6], CultureInfo.InvariantCulture), desktop.ThumbTop - 2, desktop.ThumbTop + 2);
        Assert.Equal("0", parts[7]);
        Assert.Equal("vertical-lr", parts[8]);
        Assert.Equal("0/0", parts[9]);
        var expected = new HsvColor(1, 0.25 * 359, 0.5, Color.Parse("#AA5500").ToHsv().V).ToRgb();
        Assert.Equal(expected, picked.Color);
    }

    private static async Task<(double RingX, double RingY, double ThumbTop)> LaidAsync()
    {
        var root = new XamlSources(typeof(TestApp).Assembly).Parse(ControlHarness.Xaml(Body, nameof(Tinted)));
        root.DataContext = new Tinted();
        var window = new Window { Width = 400, Height = 500, Content = root };
        window.Show();
        window.UpdateLayout();
        var spectrum = root.GetVisualDescendants().OfType<ColorSpectrum>().Single();
        var sizing = spectrum.GetVisualDescendants().OfType<Panel>().Single(part => part.Name == "PART_SizingPanel");
        var ring = spectrum.GetVisualDescendants().OfType<Panel>().Single(part => part.Name == "PART_SelectionEllipsePanel");
        var placed = new TaskCompletionSource();
        ring.PropertyChanged += (_, change) =>
        {
            if (change.Property == Canvas.LeftProperty)
            {
                placed.TrySetResult();
            }
        };
        if (!double.IsFinite(Canvas.GetLeft(ring)))
        {
            await placed.Task;
        }

        window.UpdateLayout();
        var center = ring.TranslatePoint(new Point(ring.Bounds.Width / 2, ring.Bounds.Height / 2), sizing)!.Value;
        var slider = root.GetVisualDescendants().OfType<ColorSlider>().First(part => part.IsVisible);
        var thumb = slider.GetVisualDescendants().OfType<Thumb>().Single();
        var laid = (center.X / sizing.Bounds.Width, center.Y / sizing.Bounds.Height, thumb.TranslatePoint(default, slider)!.Value.Y);
        window.Close();
        return laid;
    }
}

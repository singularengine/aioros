using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed partial class MountedPagesTests(EngineFixture fixture)
{
    private const string Body = """
        <StackPanel>
          <TextBox Text="{Binding Note}" />
          <CheckBox IsChecked="{Binding Gift}" Content="Gift" />
          <ItemsControl ItemsSource="{Binding Lines}" />
          <Button Command="{Binding AddCommand}" Content="Add" />
        </StackPanel>
        """;

    [Fact]
    [Trait("AC", "ENGINE-498")]
    public async Task APostTakesAPageMountedAheadForItAndBindsItsOwnModelsThereAsync()
    {
        var engine = new AvaloniaPageEngine(fixture.Host, fixture.Sources, 0, new PremountOptions(PerPage: 1, HeapBytes: long.MaxValue));
        var form = Form(await fixture.HtmlAsync(Body, new Basket()));
        await PostAsync(engine, Body, new Basket(), form);
        var ahead = await KeptAsync(engine);

        var model = new Basket();
        var outcome = await PostAsync(engine, Body, model, form);
        var taken = await fixture.Host.InvokeAsync(() => engine.MountedTaken, TestContext.Current.CancellationToken);
        var refilled = await KeptAsync(engine);
        var fresh = new Basket();
        var expected = await PostAsync(fixture.Engine, Body, fresh, form);

        Assert.Equal((1, 1, 1), (ahead, taken, refilled));
        Assert.Equal(["apples", "pears", "kiwis"], model.Lines);
        Assert.Equal(EngineFixture.Body(expected.Page!, fresh), EngineFixture.Body(outcome.Page!, model));
    }

    [Fact]
    [Trait("AC", "ENGINE-499")]
    public async Task PagesMountedAheadAreBoundedInAllAndSetPerPageAsync()
    {
        var bodies = Enumerable.Range(0, 4).Select(index => $"<StackPanel Tag=\"{index}\"><TextBox Text=\"{{Binding Note}}\" /></StackPanel>").ToList();
        var engine = new AvaloniaPageEngine(fixture.Host, fixture.Sources, 0, new PremountOptions(PerPage: 1, Most: 2, HeapBytes: long.MaxValue) { Pages = ImmutableDictionary<string, int>.Empty.Add(ControlHarness.Xaml(bodies[3], nameof(Basket)), 0) });

        var kept = new List<int>();
        foreach (var body in bodies)
        {
            await PostAsync(engine, body, new Basket(), ImmutableDictionary<string, string>.Empty);
            kept.Add(await KeptAsync(engine));
        }

        var each = await BackgroundWork.RunAsync(() => fixture.Host.InvokeAsync(() => bodies.ConvertAll(body => engine.MountedFor(ControlHarness.Xaml(body, nameof(Basket)), "light")), TestContext.Current.CancellationToken));

        Assert.Equal([1, 2, 2, 2], kept);
        Assert.Equal([0, 1, 1, 0], each);
    }

    private static async Task<PostOutcome> PostAsync(AvaloniaPageEngine engine, string body, Basket model, ImmutableDictionary<string, string> form) =>
        await engine.PostXamlAsync(ControlHarness.Xaml(body, nameof(Basket)), [model], form, [], "light", TestContext.Current.CancellationToken);

    /// <summary>How many pages the engine keeps once the pages it mounts after its answers are mounted: read by background work, which runs after them.</summary>
    private async Task<int> KeptAsync(AvaloniaPageEngine engine) =>
        await BackgroundWork.RunAsync(() => fixture.Host.InvokeAsync(() => engine.MountedCount, TestContext.Current.CancellationToken));

    private static ImmutableDictionary<string, string> Form(string html) =>
        ImmutableDictionary<string, string>.Empty
            .Add(Field().Match(html).Groups[1].Value, "kiwis")
            .Add("_btn", Button().Match(html).Groups[1].Value);

    [GeneratedRegex("<input[^>]*? name=\"(f[^\"]+)\"")]
    private static partial Regex Field();

    [GeneratedRegex("name=\"_btn\" value=\"([^\"]+)\"")]
    private static partial Regex Button();
}

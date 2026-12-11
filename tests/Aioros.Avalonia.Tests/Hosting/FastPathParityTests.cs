using System.Collections.Immutable;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class FastPathParityTests(EngineFixture fixture)
{
    private static readonly string[] Pages =
    [
        """
        <StackPanel>
          <TextBox Text="{Binding Note}" />
          <CheckBox IsChecked="{Binding Gift}" Content="Gift" />
          <Button Command="{Binding AddCommand}" Content="Add" />
        </StackPanel>
        """,
        """
        <StackPanel>
          <TextBox Text="{Binding Note}" />
          <ItemsControl ItemsSource="{Binding Lines}">
            <ItemsControl.ItemTemplate><DataTemplate><CheckBox Content="{Binding}" /></DataTemplate></ItemsControl.ItemTemplate>
          </ItemsControl>
          <Button Command="{Binding AddCommand}" Content="Add" />
        </StackPanel>
        """,
        """
        <StackPanel>
          <ToggleSwitch IsChecked="{Binding Gift}" />
          <Expander Header="More" IsExpanded="{Binding Open}"><TextBox Text="{Binding Note}" /></Expander>
          <Button Command="{Binding AddCommand}" Content="Add" />
        </StackPanel>
        """,
    ];

    private static readonly (bool Mounted, bool Scoped, int Page, bool Pressed, string Theme)[] Rows =
    [
        (true, false, 2, false, "dark"),
        (false, true, 2, true, "light"),
        (false, false, 1, false, "light"),
        (true, true, 1, true, "dark"),
        (false, true, 0, false, "dark"),
        (true, false, 0, true, "light"),
    ];

    [Fact]
    [Trait("AC", "ENGINE-504")]
    public async Task TheFastPathsAnswerAsAPageMountedForThePostDoesAsync()
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        var answers = new List<(string Fast, string Slow, string FastState, string SlowState, bool Took)>();
        foreach (var row in Rows)
        {
            var xaml = ControlHarness.Xaml(Pages[row.Page], nameof(Parity));
            var shown = await fixture.HtmlAsync(Pages[row.Page], new Parity());
            var form = Names.Form(shown, row.Pressed ? [("f0", "kiwis"), ("_btn", "0|")] : [("f0", "kiwis"), ("f1", "on")]);
            var fast = new AvaloniaPageEngine(fixture.Host, fixture.Sources, 0, row.Mounted ? new PremountOptions(PerPage: 1, HeapBytes: long.MaxValue) : PremountOptions.None, new FakeTimeProvider());
            var slow = new AvaloniaPageEngine(fixture.Host, fixture.Sources, 0, PremountOptions.None, new FakeTimeProvider());
            await fast.PostXamlAsync(xaml, [new Parity()], ImmutableDictionary<string, string>.Empty, [], row.Theme, TestContext.Current.CancellationToken);
            await BackgroundWork.RunAsync(() => fixture.Host.InvokeAsync(() => fast.MountedCount, TestContext.Current.CancellationToken));

            var fastModel = new Parity();
            var fastAnswer = row.Scoped
                ? await ScopedAsync(services, () => fast.PostXamlAsync(xaml, [fastModel], form, [], row.Theme, TestContext.Current.CancellationToken).AsTask())
                : await fast.PostXamlAsync(xaml, [fastModel], form, [], row.Theme, TestContext.Current.CancellationToken);
            var slowModel = new Parity();
            var slowAnswer = await slow.PostXamlAsync(xaml, [slowModel], form, [], row.Theme, TestContext.Current.CancellationToken);
            var took = await fixture.Host.InvokeAsync(() => fast.MountedTaken, TestContext.Current.CancellationToken);
            answers.Add((EngineFixture.Body(fastAnswer.Page!, fastModel), EngineFixture.Body(slowAnswer.Page!, slowModel), fastModel.State, slowModel.State, took == 1));
        }

        Assert.All(answers, answer => Assert.Equal(answer.Slow, answer.Fast));
        Assert.All(answers, answer => Assert.Equal(answer.SlowState, answer.FastState));
        Assert.Equal(Rows.Select(static row => row.Mounted), answers.Select(static answer => answer.Took));
        Assert.Contains(answers, static answer => answer.SlowState != new Parity().State);
    }

    private static async Task<PostOutcome> ScopedAsync(ServiceProvider services, Func<Task<PostOutcome>> post)
    {
        await using var scope = PostScope.Open(services.GetRequiredService<IServiceScopeFactory>());
        return await post();
    }
}

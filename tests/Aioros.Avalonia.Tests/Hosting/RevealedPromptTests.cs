using System.Net;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Forms;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed partial class RevealedPromptTests(EngineFixture fixture)
{
    private const string Body = """
        <StackPanel>
          <TextBlock Text="{Binding Plan}" />
          <Button Command="{Binding ClearCommand}" Content="Clear" />
          <Button Command="{Binding ShowCommand}" Content="Show" />
          <Button Command="{Binding NoteCommand}" Content="Note" />
          <Border IsVisible="{Binding Asking}">
            <StackPanel>
              <TextBlock Text="Discard the plan?" />
              <Button Command="{Binding KeepCommand}" Content="Keep" />
              <Button Command="{Binding DiscardCommand}" Content="Discard" />
            </StackPanel>
          </Border>
          <Border IsVisible="{Binding Noting}"><TextBlock Text="Noting" /></Border>
        </StackPanel>
        """;

    [Fact(Timeout = 60_000)]
    [Trait("AC", "ENGINE-800")]
    public async Task APartOfThePageAWaitingCommandRevealsIsAnsweredAsAPromptAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var asked = await fixture.PostInOrderAsync(Body, new Clearing(), ("_btn", "0|")).WaitAsync(token);
        var raw = EngineFixture.Body(asked.Page!, new Clearing());
        var html = Names.Ordinal(raw);
        var (keep, discard) = (Button(html, "Keep"), Button(html, "Discard"));
        var model = new Clearing();
        var answered = await fixture.PostShownAsync(Body, model, raw, ("_prompt", Prompt(html)), ("_btn", discard)).WaitAsync(token);
        var cleared = ControlHarness.OrdinalBody(answered.Page!, model);
        var shown = new Clearing();
        var ended = await fixture.PostInOrderAsync(Body, shown, ("_btn", "1|")).WaitAsync(token);
        var noting = new Clearing();
        var noted = await fixture.PostInOrderAsync(Body, noting, ("_btn", "2|")).WaitAsync(token);
        var revealed = await fixture.Engine.DispatchAsync(Scrolled, token);

        Assert.Equal(PostStatus.Rendered, asked.Status);
        Assert.Contains("Discard the plan?", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<dialog", html, StringComparison.Ordinal);
        Assert.Equal("_btn=0%7C", Prompt(html));
        Assert.Equal([keep.Split('|')[0], discard.Split('|')[0]], WebUtility.HtmlDecode(AnswersPattern().Match(html).Groups[1].Value).Split(' '));
        Assert.Equal((PostStatus.Rendered, "Nothing planned", false), (answered.Status, model.Plan, model.Asking));
        Assert.Contains("Nothing planned", cleared, StringComparison.Ordinal);
        Assert.DoesNotContain("_prompt", cleared, StringComparison.Ordinal);
        Assert.True(shown.Asking);
        Assert.DoesNotContain("_prompt", ControlHarness.OrdinalBody(ended.Page!, shown), StringComparison.Ordinal);
        Assert.Equal(("Noted", false), (noting.Plan, noted.Page is { } page && ControlHarness.OrdinalBody(page, noting).Contains("_prompt", StringComparison.Ordinal)));
        Assert.Equal(["Confirm", "1"], revealed);
    }

    private static List<string?> Scrolled()
    {
        var confirm = new Border { Name = "Confirm", IsVisible = false, Child = new StackPanel { Children = { new TextBlock { Text = "Discard the plan?" }, new Button { Content = "Discard" } } } };
        var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Height = 40, Content = new StackPanel { Children = { new TextBlock { Text = "Three pieces" }, confirm } } } };
        window.ApplyStyling();
        Realization.LayOut(window);
        var prompts = Prompts.Watch(window);
        prompts.Waits(new TaskCompletionSource().Task);
        confirm.IsVisible = true;
        Realization.LayOut(window);
        var bars = window.GetVisualDescendants().OfType<global::Avalonia.Controls.Primitives.ScrollBar>().Count(static bar => bar.IsVisible);
        var revealed = prompts.Shown().Revealed.Select(static control => control.Name).Append(bars.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
        window.Close();
        return revealed;
    }

    private static string Prompt(string html) => WebUtility.HtmlDecode(PromptPattern().Match(html).Groups[1].Value);

    private static string Button(string html, string text) => ButtonPattern().Matches(html).First(match => match.Groups[2].Value == text).Groups[1].Value;

    [GeneratedRegex("name=\"_prompt\" value=\"([^\"]*)\"")]
    private static partial Regex PromptPattern();

    [GeneratedRegex("<input type=\"hidden\" name=\"_answers\" value=\"([^\"]*)\">")]
    private static partial Regex AnswersPattern();

    [GeneratedRegex("name=\"_btn\" value=\"([^\"]*)\"[^>]*>(?:<[^>]+>)*([^<]*)<")]
    private static partial Regex ButtonPattern();
}

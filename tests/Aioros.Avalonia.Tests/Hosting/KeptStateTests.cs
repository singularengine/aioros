using System.Collections.Immutable;
using System.Net;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Models;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed partial class KeptStateTests(EngineFixture fixture)
{
    private const string Purpose = "Aioros.Keep /kept 0:Count,0:IsOpen,0:Note";

    private static readonly ImmutableArray<KeptMember> Members =
    [
        new(0, "Count", static model => KeptValues.Format(((KeptTally)model).Count), static (model, text) => KeptValues.TryValue<int>(text, out var count) && Set(() => ((KeptTally)model).Count = count)),
        new(0, "IsOpen", static model => KeptValues.Format(((KeptTally)model).IsOpen), static (model, text) => KeptValues.TryBool(text, out var open) && Set(() => ((KeptTally)model).IsOpen = open)),
        new(0, "Note", static model => ((KeptTally)model).Note, static (model, text) => Set(() => ((KeptTally)model).Note = text ?? string.Empty)),
    ];

    private int _loads;
    private ImmutableList<string> _heard = [];

    [Fact]
    [Trait("AC", "SSR-501")]
    public async Task OnlyTheKeptMembersAPostChangedTravelAsync()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        var first = await client.GetStringAsync(new Uri("/kept", UriKind.Relative), TestContext.Current.CancellationToken);
        var added = await PostAsync(client, PressedForms.Press(first, "Add"));
        var posted = await added.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.DoesNotContain("name=\"_k\"", first, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        Assert.Contains("Count 1", posted, StringComparison.Ordinal);
        Assert.True(Seal(app).For(Purpose).TryOpen(Kept(posted), out var opened));
        Assert.Equal(Purpose + "\n{\"0\":\"1\"}", opened);
        Assert.False(Seal(app).TryOpen(Kept(posted), out _));
    }

    [Fact]
    [Trait("AC", "SSR-502")]
    public async Task AKeptStateTheServerDidNotWriteIsRefusedAsync()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();
        var page = await client.GetStringAsync(new Uri("/kept", UriKind.Relative), TestContext.Current.CancellationToken);
        var form = PressedForms.Press(page, "Add");
        var added = await (await PostAsync(client, form)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var sealedValue = Kept(added);
        var seal = Seal(app).For(Purpose);
        var heard = _heard.Count;
        string[] refused =
        [
            sealedValue[..^2] + (sealedValue[^2] == 'A' ? "B" : "A") + sealedValue[^1],
            Purpose + "\n{\"0\":\"5\"}",
            Seal(app).For("Aioros.Keep /other 0:Count,0:IsOpen,0:Note").Seal("Aioros.Keep /other 0:Count,0:IsOpen,0:Note\n{\"0\":\"5\"}"),
            seal.Seal("Aioros.Keep /other 0:Count,0:IsOpen,0:Note\n{\"0\":\"5\"}"),
            seal.Seal(Purpose + "\n{\"0\":\"five\"}"),
            seal.Seal(Purpose + "\n{\"7\":\"1\"}"),
            seal.Seal(Purpose + "\n[\"1\"]"),
            new string('A', KeptStates.MaxLength + 1),
        ];

        foreach (var value in refused)
        {
            using var answer = await PostAsync(client, form.SetItem(KeptStates.Field, value));

            Assert.Equal(HttpStatusCode.SeeOther, answer.StatusCode);
            Assert.Equal("/kept", answer.Headers.Location?.OriginalString);
        }

        Assert.Equal(heard, Volatile.Read(ref _heard).Count);
    }

    [Fact]
    [Trait("AC", "SSR-503")]
    public async Task KeptStateReachesAModelCreatedAgainAfterTheCommandAsync()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        var first = await client.GetStringAsync(new Uri("/kept", UriKind.Relative), TestContext.Current.CancellationToken);
        var added = await (await PostAsync(client, PressedForms.Press(first, "Add"))).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var opened = await (await PostAsync(client, PressedForms.Press(added, "Open"))).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Contains("Count 1", added, StringComparison.Ordinal);
        Assert.Contains("Generation 3", added, StringComparison.Ordinal);
        Assert.Contains("Count 1", opened, StringComparison.Ordinal);
        Assert.Contains("Open True", opened, StringComparison.Ordinal);
        Assert.Contains("Generation 5", opened, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "SSR-504")]
    public async Task KeptStateIsRestoredBeforeTheFieldsAndTheCommandAsync()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        var first = await client.GetStringAsync(new Uri("/kept", UriKind.Relative), TestContext.Current.CancellationToken);
        var note = Controls.Names.Fields(first)[0];
        var added = await (await PostAsync(client, PressedForms.Press(first, "Add").SetItem(note, "old"))).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(Seal(app).For(Purpose).TryOpen(Kept(added), out var opened));
        using var checkedPage = await PostAsync(client, PressedForms.Press(added, "Check").SetItem(note, "typed"));

        Assert.Equal(Purpose + "\n{\"0\":\"1\",\"2\":\"old\"}", opened);
        Assert.Equal(HttpStatusCode.OK, checkedPage.StatusCode);
        Assert.Equal("1/typed", Volatile.Read(ref _heard)[^1]);
    }

    private static bool Set(Action set)
    {
        set();
        return true;
    }

    private Task<WebApplication> StartAsync()
    {
        var loader = new LoaderDefinition(
            (_, _, _) => ValueTask.FromResult(new LoaderOutcome(Interlocked.Increment(ref _loads))),
            (_, data) => new KeptTally((int)data!, said => ImmutableInterlocked.Update(ref _heard, static (heard, said) => heard.Add(said), said)));
        var page = new PageDefinition("/kept", "Pages/Kept/Page.axaml", static _ => null, []) { Loader = loader, Kept = Members };
        return PageServer.StartAsync(fixture, page);
    }

    private static IStateSeal Seal(WebApplication app) => app.Services.GetRequiredService<IStateSeal>();

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, ImmutableDictionary<string, string> form)
    {
        using var content = new FormUrlEncodedContent(form);
        return await client.PostAsync(new Uri("/kept", UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    private static string Kept(string html) => WebUtility.HtmlDecode(KeptInput().Match(html).Groups[1].Value);

    [GeneratedRegex("<input type=\"hidden\" name=\"_k\" value=\"([^\"]+)\">")]
    private static partial Regex KeptInput();
}

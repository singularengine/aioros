using System.Collections.Immutable;
using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Models;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed partial class KeptStateTests(EngineFixture fixture)
{
    private const string Members = "0:Count,0:IsOpen,0:Note,0:Shelf,0:Picked";

    private static readonly ImmutableArray<KeptMember> Kept =
    [
        new(0, "Count", static model => KeptValues.Format(((KeptTally)model).Count), static (model, text) => KeptValues.TryValue<int>(text, out var count) && Set(() => ((KeptTally)model).Count = count)),
        new(0, "IsOpen", static model => KeptValues.Format(((KeptTally)model).IsOpen), static (model, text) => KeptValues.TryBool(text, out var open) && Set(() => ((KeptTally)model).IsOpen = open)),
        new(0, "Note", static model => ((KeptTally)model).Note, static (model, text) => Set(() => ((KeptTally)model).Note = text ?? string.Empty)),
        new(0, "Shelf", static model => KeptValues.Format(((KeptTally)model).Shelf), static (model, text) => KeptValues.TryValue<int>(text, out var shelf) && Set(() => ((KeptTally)model).Shelf = shelf)),
        new(0, "Picked", static model => KeptValues.Join(((KeptTally)model).Picked.Select(static item => (string?)KeptValues.Format(item))), static (model, text) => KeptValues.TrySplit(text, out var items) && Set(() => ((KeptTally)model).Picked = [.. items.Select(static item => int.Parse(item!, System.Globalization.CultureInfo.InvariantCulture))])) { Collection = true },
    ];

    private static readonly ImmutableArray<KeptMember> Customizing =
    [
        new(0, "Count", static model => KeptValues.Format(((DishCustomizer)model).Count), static (model, text) => KeptValues.TryValue<int>(text, out var count) && Set(() => ((DishCustomizer)model).Count = count)),
        new(0, "Options", static model => KeptItems.Join(((DishCustomizer)model).Options, static option => option.Name, static option => KeptValues.Format(option.IsOn)), static (model, text) => Refilled(((DishCustomizer)model).Options, text)) { Collection = true },
        new(0, "CustomizingId", static model => ((DishCustomizer)model).CustomizingId, static (model, text) => Set(() => ((DishCustomizer)model).Hold(text ?? string.Empty)))
        {
            Replay = static (model, text) => Set(() => ((DishCustomizer)model).CustomizingId = text ?? string.Empty),
            Replays = true,
            Builds = ["Options"],
        },
    ];

    private static readonly ImmutableArray<KeptMember> Offset =
    [
        new(0, "Offset", static model => KeptValues.Format(((SectionLine)model).Offset), static (model, text) => KeptValues.TryValue<int>(text, out var offset) && Set(() => ((SectionLine)model).Offset = offset))
        {
            Replay = static (model, text) => KeptValues.TryValue<int>(text, out var offset) && Set(() => ((SectionLine)model).Offset = offset),
            Replays = true,
        },
    ];

    private int _loads;
    private bool _createdOnAvalonia;
    private int _shelves = 10;
    private ImmutableList<string> _heard = [];

    [Fact]
    [Trait("AC", "SSR-501")]
    public async Task OnlyTheKeptMembersAPostChangedTravelAsync()
    {
        await using var app = await StartAsync();
        var visitor = new Visitor(app);

        var first = await visitor.GetAsync("/kept");
        var (status, posted) = await visitor.PostAsync("/kept", PressedForms.Press(first, "Add"));

        Assert.Contains("<input type=\"hidden\" name=\"_k\" value=\"\">", first, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Count 1", posted, StringComparison.Ordinal);
        Assert.Equal(Digest("/kept", visitor.Id) + "\n{\"0\":\"1\"}", Open(app, "/kept", visitor.Id, posted));
        Assert.False(Seal(app).TryOpen(KeptOf(posted), out _));
    }

    [Fact]
    [Trait("AC", "SSR-502")]
    public async Task AKeptStateTheServerDidNotWriteIsRefusedAsync()
    {
        await using var app = await StartAsync();
        var visitor = new Visitor(app);
        var page = await visitor.GetAsync("/kept");
        var form = PressedForms.Press(page, "Add");
        var added = (await visitor.PostAsync("/kept", form)).Html;
        var sealedValue = KeptOf(added);
        var purpose = Purpose("/kept", visitor.Id);
        var seal = Seal(app).For(purpose, TimeSpan.FromHours(1));
        var heard = _heard.Count;
        string[] refused =
        [
            sealedValue[..^2] + (sealedValue[^2] == 'A' ? "B" : "A") + sealedValue[^1],
            purpose + "\n{\"0\":\"5\"}",
            Seal(app).For(Purpose("/other", visitor.Id), TimeSpan.FromHours(1)).Seal(Digest("/other", visitor.Id) + "\n{\"0\":\"5\"}"),
            seal.Seal(Digest("/other", visitor.Id) + "\n{\"0\":\"5\"}"),
            seal.Seal(KeptStates.Digest(purpose) + "\n{\"0\":\"five\"}"),
            seal.Seal(KeptStates.Digest(purpose) + "\n{\"9\":\"1\"}"),
            seal.Seal(KeptStates.Digest(purpose) + "\n[\"1\"]"),
            seal.Seal(KeptStates.Digest(purpose) + "\n{\"c\":\"xx-nowhere|en\"}"),
            new string('A', KeptStates.MaxLength + 1),
        ];

        foreach (var value in refused)
        {
            var (status, _, location) = await visitor.SendAsync("/kept", form.SetItem(KeptStates.Field, value));

            Assert.Equal(HttpStatusCode.SeeOther, status);
            Assert.Equal("/kept", location);
        }

        Assert.Equal(heard, Volatile.Read(ref _heard).Count);
    }

    [Fact]
    [Trait("AC", "SSR-503")]
    public async Task KeptStateReachesAModelCreatedAgainAfterTheCommandAsync()
    {
        await using var app = await StartAsync();
        var visitor = new Visitor(app);

        var first = await visitor.GetAsync("/kept");
        var added = (await visitor.PostAsync("/kept", PressedForms.Press(first, "Add"))).Html;
        var opened = (await visitor.PostAsync("/kept", PressedForms.Press(added, "Open"))).Html;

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
        var visitor = new Visitor(app);

        var first = await visitor.GetAsync("/kept");
        var note = Controls.Names.Fields(first)[0];
        var added = (await visitor.PostAsync("/kept", PressedForms.Press(first, "Add").SetItem(note, "old"))).Html;
        var opened = Open(app, "/kept", visitor.Id, added);
        var (status, _) = await visitor.PostAsync("/kept", PressedForms.Press(added, "Check").SetItem(note, "typed"));

        Assert.Equal(Digest("/kept", visitor.Id) + "\n{\"0\":\"1\",\"2\":\"old\"}", opened);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("1/typed", Volatile.Read(ref _heard)[^1]);
    }

    [Fact]
    [Trait("AC", "SSR-505")]
    public async Task AKeptStateOpensOnlyForThePageAndTheVisitorItWasWrittenForAsync()
    {
        await using var app = await StartAsync();
        var a = new Visitor(app);
        var b = new Visitor(app);
        var ada = new Visitor(app, "ada");
        var bob = new Visitor(app, "bob");

        var mine = PressedForms.Press((await a.PostAsync("/kept/1", PressedForms.Press(await a.GetAsync("/kept/1"), "Add"))).Html, "Check");
        var hers = PressedForms.Press((await ada.PostAsync("/kept/1", PressedForms.Press(await ada.GetAsync("/kept/1"), "Add"))).Html, "Check");
        await b.GetAsync("/kept/1");
        await b.PostAsync("/kept/1", PressedForms.Press(await b.GetAsync("/kept/1"), "Open"));
        var heard = Volatile.Read(ref _heard).Count;

        var otherPage = await a.SendAsync("/kept/2", mine);
        var otherVisitor = await b.SendAsync("/kept/1", mine);
        var otherUser = await bob.SendAsync("/kept/1", hers);
        var refusedHeard = Volatile.Read(ref _heard).Count;
        var own = await a.SendAsync("/kept/1", mine);
        var hersAgain = await ada.SendAsync("/kept/1", hers);

        Assert.Equal((HttpStatusCode.SeeOther, "/kept/2"), (otherPage.Status, otherPage.Location));
        Assert.Equal((HttpStatusCode.SeeOther, "/kept/1"), (otherVisitor.Status, otherVisitor.Location));
        Assert.Equal((HttpStatusCode.SeeOther, "/kept/1"), (otherUser.Status, otherUser.Location));
        Assert.Equal(heard, refusedHeard);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (own.Status, hersAgain.Status));
        Assert.Equal(["1/", "1/"], Volatile.Read(ref _heard).Skip(refusedHeard));
    }

    [Fact]
    [Trait("AC", "SSR-506")]
    public async Task AKeptStateExpiresAsync()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var app = await StartAsync(services => services.AddSingleton<TimeProvider>(clock));
        var visitor = new Visitor(app);
        var added = (await visitor.PostAsync("/kept", PressedForms.Press(await visitor.GetAsync("/kept"), "Add"))).Html;
        var check = PressedForms.Press(added, "Check");

        clock.Advance(TimeSpan.FromHours(7));
        var fresh = await visitor.SendAsync("/kept", check);
        clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        var heard = Volatile.Read(ref _heard).Count;
        var expired = await visitor.SendAsync("/kept", check);

        Assert.Equal(TimeSpan.FromHours(8), new SsrOptions().KeptStateLifetime);
        Assert.Equal(HttpStatusCode.OK, fresh.Status);
        Assert.Equal("1/", Volatile.Read(ref _heard)[heard - 1]);
        Assert.Equal((HttpStatusCode.SeeOther, "/kept"), (expired.Status, expired.Location));
        Assert.Equal(heard, Volatile.Read(ref _heard).Count);
    }

    [Fact]
    [Trait("AC", "SSR-507")]
    public async Task WithoutASealNothingIsKeptAsync()
    {
        await using var app = await StartAsync(static services => services.RemoveAll<IStateSeal>());
        var visitor = new Visitor(app);
        var first = await visitor.GetAsync("/kept");
        var (status, added) = await visitor.PostAsync("/kept", PressedForms.Press(first, "Add"));
        var heard = Volatile.Read(ref _heard).Count;

        var plain = await visitor.SendAsync("/kept", PressedForms.Press(first, "Add").SetItem(KeptStates.Field, Purpose("/kept", visitor.Id) + "\n{\"0\":\"5\"}"));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.DoesNotContain("name=\"_k\"", added, StringComparison.Ordinal);
        Assert.Equal((HttpStatusCode.SeeOther, "/kept"), (plain.Status, plain.Location));
        Assert.Equal(heard, Volatile.Read(ref _heard).Count);
    }

    [Fact]
    [Trait("AC", "SSR-508")]
    public async Task AKeptStateTheAppCannotTakeBackIsNeverAServerErrorAsync()
    {
        await using var app = await StartAsync();
        var visitor = new Visitor(app);
        var first = await visitor.GetAsync("/kept");
        var shelved = (await visitor.PostAsync("/kept", PressedForms.Press(first, "Shelve"))).Html;
        Volatile.Write(ref _shelves, 2);
        var shrunk = await visitor.SendAsync("/kept", PressedForms.Press(shelved, "Add"));
        Volatile.Write(ref _shelves, 10);

        var (filledStatus, filled) = await visitor.PostAsync("/kept", PressedForms.Press(first, "Fill"));
        var warned = fixture.Logs.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("Picked", StringComparison.Ordinal) && entry.Message.Contains("/kept", StringComparison.Ordinal));
        var (nextStatus, _) = await visitor.PostAsync("/kept", PressedForms.Press(filled, "Add"));

        Assert.Equal((HttpStatusCode.SeeOther, "/kept"), (shrunk.Status, shrunk.Location));
        Assert.Equal(HttpStatusCode.OK, filledStatus);
        Assert.DoesNotContain("\"4\"", Open(app, "/kept", visitor.Id, filled), StringComparison.Ordinal);
        Assert.True(warned);
        Assert.Equal(HttpStatusCode.OK, nextStatus);
    }

    [Fact]
    [Trait("AC", "SSR-681")]
    public async Task TheLongestCarriedStateIsTheAppsToSetAsync()
    {
        await using var app = await StartAsync(static services => ((SsrOptions)services.Single(static service => service.ServiceType == typeof(SsrOptions)).ImplementationInstance!).KeptStateMaxLength = 4096);
        var visitor = new Visitor(app);
        var first = await visitor.GetAsync("/kept");

        var (writtenStatus, written) = await visitor.PostAsync("/kept", PressedForms.Press(first, "Write"));
        var warning = fixture.Logs.Entries.LastOrDefault(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("Note", StringComparison.Ordinal) && entry.Message.Contains("/kept", StringComparison.Ordinal));
        var (nextStatus, next) = await visitor.PostAsync("/kept", PressedForms.Press(written, "Add"));
        var longer = await visitor.SendAsync("/kept", PressedForms.Press(first, "Add").SetItem(KeptStates.Field, new string('A', 4097)));

        Assert.Equal(HttpStatusCode.OK, writtenStatus);
        Assert.Equal(Digest("/kept", visitor.Id) + "\n{\"0\":\"1\",\"o\":\"2\"}", Open(app, "/kept", visitor.Id, written));
        Assert.Contains("SsrOptions.KeptStateMaxLength", warning?.Message, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, nextStatus);
        Assert.Contains("Count 2", next, StringComparison.Ordinal);
        Assert.Equal((HttpStatusCode.SeeOther, "/kept"), (longer.Status, longer.Location));
        Assert.Throws<ArgumentOutOfRangeException>(static () => new SsrOptions().KeptStateMaxLength = 1023);
    }

    [Fact]
    [Trait("AC", "SSR-683")]
    public async Task AMemberWhoseHooksBuildWhatAPostLeftOutIsRestoredThroughItsSetterAsync()
    {
        var kept = Kept.SetItem(0, Kept[0] with
        {
            Replay = (model, text) =>
            {
                ImmutableInterlocked.Update(ref _heard, static (heard, text) => heard.Add("replay " + text + (global::Avalonia.Threading.Dispatcher.UIThread.CheckAccess() ? " on Avalonia's thread" : " elsewhere")), text);
                return Kept[0].Write(model, text);
            },
            Builds = ["Note"],
        });
        await using var app = await StartAsync(static services => ((SsrOptions)services.Single(static service => service.ServiceType == typeof(SsrOptions)).ImplementationInstance!).KeptStateMaxLength = 4096, kept);
        var visitor = new Visitor(app);
        var first = await visitor.GetAsync("/kept");

        var added = (await visitor.PostAsync("/kept", PressedForms.Press(first, "Add"))).Html;
        var written = (await visitor.PostAsync("/kept", PressedForms.Press(added, "Write"))).Html;
        var replays = _heard.Count(static said => said.StartsWith("replay", StringComparison.Ordinal));
        var (status, next) = await visitor.PostAsync("/kept", PressedForms.Press(written, "Add"));

        Assert.Equal(Digest("/kept", visitor.Id) + "\n{\"0\":\"2\",\"o\":\"2\"}", Open(app, "/kept", visitor.Id, written));
        Assert.Equal(0, replays);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Count 3", next, StringComparison.Ordinal);
        Assert.Equal(["replay 2" + (Volatile.Read(ref _createdOnAvalonia) ? " on Avalonia's thread" : " elsewhere")], _heard.Where(static said => said.StartsWith("replay", StringComparison.Ordinal)));
    }

    [Fact]
    [Trait("AC", "SSR-942")]
    public async Task AListAReplayedMemberBuildsIsRestoredAfterThatMemberAsync()
    {
        await using var app = await PageServer.StartWithAsync(fixture, static _ => { }, static _ => { }, new PageDefinition("/customized", "Pages/Customized/Page.axaml", static _ => new DishCustomizer(), []) { Kept = Customizing });
        var visitor = new Visitor(app);
        var first = await visitor.GetAsync("/customized");

        var customized = await visitor.PostAsync("/customized", PressedForms.Press(first, "Customize"));
        var turned = await visitor.PostAsync("/customized", PressedForms.Press(customized.Html, "Turn"));
        var added = await visitor.PostAsync("/customized", PressedForms.Press(turned.Html, "Add"));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK], [customized.Status, turned.Status, added.Status]);
        Assert.Equal(["Count 1", "Hooks 1", "Spicy False", "Extra True"], Texts(added.Html));
    }

    [Fact]
    [Trait("AC", "SSR-943")]
    public async Task AReplayedMembersHooksBuildOnTheThreadThatRunsThePostAsync()
    {
        await using var app = await PageServer.StartPlannedAsync(fixture, fixture.Engine, PageServer.Page("/section", "SectionLine", static _ => new SectionLine()) with { Kept = Offset, AnywhereCommands = ["NudgeCommand"] });
        var visitor = new Visitor(app);
        var first = await visitor.GetAsync("/section");

        var once = await visitor.PostAsync("/section", PressedForms.Press(first, "Nudge"));
        var twice = await visitor.PostAsync("/section", PressedForms.Press(once.Html, "Nudge"));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK], [once.Status, twice.Status]);
        Assert.Contains("Offset 2", twice.Html, StringComparison.Ordinal);
        Assert.Contains("d=\"M0 2L40 2\"", twice.Html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "SSR-944")]
    public async Task APostOnAPageWhoseModelsUseAvaloniaRunsOnAvaloniasThreadAsync()
    {
        await using var app = await PageServer.StartPlannedAsync(fixture, fixture.Engine, PageServer.Page("/section", "SectionLine", static _ => new SectionLine()) with { Kept = Offset, AnywhereCommands = ["StepCommand"], ModelsUseAvalonia = true });
        var visitor = new Visitor(app);
        var first = await visitor.GetAsync("/section");

        var nudged = await visitor.PostAsync("/section", PressedForms.Press(first, "Nudge"));
        var stepped = await visitor.PostAsync("/section", PressedForms.Press(nudged.Html, "Step"));
        var again = await visitor.PostAsync("/section", PressedForms.Press(stepped.Html, "Nudge"));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK], [nudged.Status, stepped.Status, again.Status]);
        Assert.Contains("Offset 3", again.Html, StringComparison.Ordinal);
        Assert.Contains("d=\"M0 3L40 3\"", again.Html, StringComparison.Ordinal);
    }

    private static bool Refilled(System.Collections.ObjectModel.ObservableCollection<DishOption> options, string? text)
    {
        if (!KeptItems.TryRead(options, text, static option => option.Name, static (option, state) => KeptValues.TryBool(state, out var on) && Set(() => option.IsOn = on), null, out var items))
        {
            return false;
        }

        KeptItems.Refill(options, items);
        return true;
    }

    private static List<string> Texts(string html) =>
        [.. Regex.Matches(html, ">(Count [0-9]+|Hooks [0-9]+|(?:Spicy|Extra)[^<]*)<").Select(static match => WebUtility.HtmlDecode(match.Groups[1].Value))];

    private KeptTally? Created(bool onAvalonia)
    {
        Volatile.Write(ref _createdOnAvalonia, onAvalonia);
        return null;
    }

    private static string Purpose(string path, string visitor) => "Aioros.Keep " + path + " " + visitor + " " + Members;

    private static string Digest(string path, string visitor) => KeptStates.Digest(Purpose(path, visitor));

    private static bool Set(Action set)
    {
        set();
        return true;
    }

    private Task<WebApplication> StartAsync(Action<IServiceCollection>? services = null, ImmutableArray<KeptMember> kept = default)
    {
        kept = kept.IsDefault ? Kept : kept;
        var loader = new LoaderDefinition(
            (_, _, _) => ValueTask.FromResult(new LoaderOutcome(Interlocked.Increment(ref _loads))),
            (_, data) => Created(global::Avalonia.Threading.Dispatcher.UIThread.CheckAccess()) ?? new KeptTally((int)data!, said => ImmutableInterlocked.Update(ref _heard, static (heard, said) => heard.Add(said), said), Volatile.Read(ref _shelves)));
        return PageServer.StartWithAsync(
            fixture,
            services ?? (static _ => { }),
            static app => app.Use(static (http, next) =>
            {
                if (http.Request.Headers["X-Test-User"].ToString() is { Length: > 0 } user)
                {
                    http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user)], "Test"));
                }

                return next(http);
            }),
            new PageDefinition("/kept", "Pages/Kept/Page.axaml", static _ => null, []) { Loader = loader, Kept = kept },
            new PageDefinition("/kept/{id}", "Pages/Kept/Page.axaml", static _ => null, []) { Loader = loader, Kept = kept });
    }

    private static IStateSeal Seal(WebApplication app) => app.Services.GetRequiredService<IStateSeal>();

    private static string Open(WebApplication app, string path, string visitor, string html)
    {
        Assert.True(Seal(app).For(Purpose(path, visitor), TimeSpan.FromHours(1)).TryOpen(KeptOf(html), out var opened));
        return opened;
    }

    private static string KeptOf(string html) => WebUtility.HtmlDecode(KeptInput().Match(html).Groups[1].Value);

    [GeneratedRegex("<input type=\"hidden\" name=\"_k\" value=\"([^\"]+)\">")]
    private static partial Regex KeptInput();

    [GeneratedRegex("aioros-visitor=([0-9a-f]{32})")]
    private static partial Regex VisitorCookie();

    /// <summary>A browser without the script: its visitor cookie, or the user the test signs in.</summary>
    private sealed class Visitor(WebApplication app, string? user = null)
    {
        private readonly HttpClient _client = app.GetTestClient();
        private string? _cookie;

        public string Id => user is null ? "browser:" + _cookie : "user:Test:" + user;

        public async Task<string> GetAsync(string path)
        {
            using var request = Request(HttpMethod.Get, path);
            using var answer = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            Remember(answer);
            return await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        }

        public async Task<(HttpStatusCode Status, string Html)> PostAsync(string path, ImmutableDictionary<string, string> form)
        {
            var (status, html, _) = await SendAsync(path, form);
            return (status, html);
        }

        public async Task<(HttpStatusCode Status, string Html, string? Location)> SendAsync(string path, ImmutableDictionary<string, string> form)
        {
            using var request = Request(HttpMethod.Post, path);
            using var content = new FormUrlEncodedContent(form);
            request.Content = content;
            using var answer = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            Remember(answer);
            return (answer.StatusCode, await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), answer.Headers.Location?.OriginalString);
        }

        private HttpRequestMessage Request(HttpMethod method, string path)
        {
            var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
            if (_cookie is not null)
            {
                request.Headers.Add("Cookie", "aioros-visitor=" + _cookie);
            }

            if (user is not null)
            {
                request.Headers.Add("X-Test-User", user);
            }

            return request;
        }

        private void Remember(HttpResponseMessage answer)
        {
            if (answer.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Select(cookie => VisitorCookie().Match(cookie)).FirstOrDefault(match => match.Success) is { } issued)
            {
                _cookie = issued.Groups[1].Value;
            }
        }
    }
}

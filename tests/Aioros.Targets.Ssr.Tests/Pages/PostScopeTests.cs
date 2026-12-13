using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class PostScopeTests
{
    [Fact]
    [Trait("AC", "SSR-490")]
    public async Task WithLivePromptsOnAPostsModelsLiveInAScopeOfItsOwnAsync()
    {
        await using var root = new ServiceCollection().AddScoped<Exclusive>().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        var on = await PostAsync(root, livePrompts: true);
        var whileAnswered = on.Model?.Disposed;
        await on.Completing.CompleteAsync();
        var off = await PostAsync(root, livePrompts: false);

        Assert.NotNull(on.Seen);
        Assert.NotSame(on.Request, on.Model);
        Assert.Same(on.Own, on.Model);
        Assert.False(whileAnswered);
        Assert.True(on.Model?.Disposed);
        Assert.Null(off.Seen);
        Assert.Same(off.Request, off.Model);
    }

    [Fact]
    [Trait("AC", "SSR-494")]
    public async Task APostsOwnScopeNamesItsVisitorAsync()
    {
        await using var root = new ServiceCollection().AddScoped<Exclusive>().BuildServiceProvider();

        var user = await PostAsync(root, livePrompts: true, prepare: http => http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ada")], "Test")));
        var first = await PostAsync(root, livePrompts: true);
        var issued = first.Http.Response.Headers.SetCookie.ToString();
        var cookie = Regex.Match(issued, "^aioros-visitor=([^;]*);").Groups[1].Value;
        var again = await PostAsync(root, livePrompts: true, prepare: http => http.Request.Headers.Cookie = "aioros-visitor=" + cookie);
        var forged = await PostAsync(root, livePrompts: true, prepare: http => http.Request.Headers.Cookie = "aioros-visitor=Not-A-Browser");

        Assert.Equal("user:Test:ada", user.Seen?.Visitor);
        Assert.Equal(0, user.Http.Response.Headers.SetCookie.Count);
        Assert.Matches("^[0-9a-f]{32}$", cookie);
        Assert.Contains("httponly", issued, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", issued, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("browser:" + cookie, first.Seen?.Visitor);
        Assert.Equal("browser:" + cookie, again.Seen?.Visitor);
        Assert.Equal(0, again.Http.Response.Headers.SetCookie.Count);
        Assert.Matches("^browser:[0-9a-f]{32}$", forged.Seen?.Visitor);
        Assert.NotEqual(first.Seen?.Visitor, forged.Seen?.Visitor);
    }

    [Fact]
    [Trait("AC", "SSR-495")]
    public async Task APostsOwnScopeIsFilledByTheAppAndTheHostWarnsWithoutItAsync()
    {
        await using var root = new ServiceCollection().AddScoped<Exclusive>().AddScoped<Tenant>().BuildServiceProvider();
        static void Acme(HttpContext http) => http.RequestServices.GetRequiredService<Tenant>().Name = "acme";

        var empty = await PostAsync(root, livePrompts: true, prepare: Acme);
        var filled = await PostAsync(root, livePrompts: true, prepare: Acme, fill: static (http, services) => services.GetRequiredService<Tenant>().Name = http.RequestServices.GetRequiredService<Tenant>().Name);
        var warned = new List<string>();
        foreach (var fill in new Action<HttpContext, IServiceProvider>?[] { null, static (_, _) => { } })
        {
            var logs = new RecordedLogs();
            await using var host = new ServiceCollection().AddLogging(logging => logging.AddProvider(logs)).AddAiorosPages(new SsrOptions { LivePrompts = true, FillPostScope = fill }).BuildServiceProvider();
            foreach (var hosted in host.GetServices<IHostedService>())
            {
                await hosted.StartAsync(TestContext.Current.CancellationToken);
            }

            warned.Add(string.Join('|', logs.Entries.Where(static entry => entry.Level == LogLevel.Warning && entry.Category.StartsWith("Aioros.", StringComparison.Ordinal)).Select(static entry => entry.Category)));
        }

        Assert.Null(empty.Tenant);
        Assert.Equal("acme", filled.Tenant);
        Assert.Equal(["Aioros.Pages.LivePrompts", string.Empty], warned);
    }

    private static async Task<Posted> PostAsync(ServiceProvider root, bool livePrompts, Action<DefaultHttpContext>? prepare = null, Action<HttpContext, IServiceProvider>? fill = null)
    {
        var scope = root.CreateAsyncScope();
        Exclusive? model = null;
        PostScope? seen = null;
        Exclusive? own = null;
        string? tenant = null;
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => throw new InvalidOperationException("A view model with a loader is created from its data."), [])
        {
            Loader = new LoaderDefinition(
                static (_, _, _) => ValueTask.FromResult(new LoaderOutcome("data")),
                (services, data) =>
                {
                    model ??= services.GetRequiredService<Exclusive>();
                    return new Model((string)data!);
                }),
        };
        var site = new Site(new SsrOptions { LivePrompts = livePrompts, FillPostScope = fill });
        site.Engine.Command = _ =>
        {
            seen = PostScope.Current;
            own = seen?.Services.GetRequiredService<Exclusive>();
            tenant = seen?.Services.GetService<Tenant>()?.Name;
            return ValueTask.CompletedTask;
        };
        var completing = new CompletingResponse();
        var http = Site.Http();
        http.Features.Set<IHttpResponseFeature>(completing);
        http.RequestServices = scope.ServiceProvider;
        http.Request.Method = "POST";
        http.Request.ContentType = "application/x-www-form-urlencoded";
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("_btn=0%7C"));
        prepare?.Invoke(http);

        await site.Handler.PostAsync(http, page);

        return new Posted(scope.ServiceProvider.GetRequiredService<Exclusive>(), model, seen, own, completing) { Http = http, Tenant = tenant };
    }

    private sealed record Posted(Exclusive Request, Exclusive? Model, PostScope? Seen, Exclusive? Own, CompletingResponse Completing)
    {
        public required DefaultHttpContext Http { get; init; }

        public string? Tenant { get; init; }
    }

    /// <summary>A scoped holder a middleware fills for the request, as a multi-tenant app's tenant is.</summary>
    private sealed class Tenant
    {
        public string? Name { get; set; }
    }

    /// <summary>A response that runs what was registered on its completion when the test completes it, as the server does once the response is sent.</summary>
    private sealed class CompletingResponse : HttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _completed = [];

        public override void OnCompleted(Func<object, Task> callback, object state) => _completed.Add((callback, state));

        public async Task CompleteAsync()
        {
            foreach (var (callback, state) in _completed)
            {
                await callback(state);
            }
        }
    }
}

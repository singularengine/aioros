using System.Text;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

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

    private static async Task<Posted> PostAsync(ServiceProvider root, bool livePrompts)
    {
        var scope = root.CreateAsyncScope();
        Exclusive? model = null;
        PostScope? seen = null;
        Exclusive? own = null;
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
        var site = new Site(new SsrOptions { LivePrompts = livePrompts });
        site.Engine.Command = _ =>
        {
            seen = PostScope.Current;
            own = seen?.Services.GetRequiredService<Exclusive>();
            return ValueTask.CompletedTask;
        };
        var completing = new CompletingResponse();
        var http = Site.Http();
        http.Features.Set<IHttpResponseFeature>(completing);
        http.RequestServices = scope.ServiceProvider;
        http.Request.Method = "POST";
        http.Request.ContentType = "application/x-www-form-urlencoded";
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("_btn=0%7C"));

        await site.Handler.PostAsync(http, page);

        return new Posted(scope.ServiceProvider.GetRequiredService<Exclusive>(), model, seen, own, completing);
    }

    private sealed record Posted(Exclusive Request, Exclusive? Model, PostScope? Seen, Exclusive? Own, CompletingResponse Completing);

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

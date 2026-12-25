using System.Buffers;
using System.Collections.Immutable;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Forms;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Hosting;

public sealed class AvaloniaPageEngine : IPageEngine, IPageCapture, IUiThread, IModelThread, IEngineDrain
{
    private readonly AvaloniaHost _host;
    private readonly XamlSources _sources;
    private readonly HeldChanges _held = new();
    private readonly Incremental.KeptPages _kept;
    private readonly MountedPages _mounted;
    private readonly LivePrompts _live;

    /// <summary>
    /// The engine, keeping at most <paramref name="keptPages"/> realized pages between development answers once XAML was
    /// reloaded (per route, theme and design render, the one answered longest ago leaving first; none with 0).
    /// </summary>
    public AvaloniaPageEngine(AvaloniaHost host, XamlSources sources, int keptPages = Incremental.KeptPages.DefaultLimit)
        : this(host, sources, keptPages, PremountOptions.None)
    {
    }

    /// <summary>The engine, keeping pages mounted ahead of the posts that leave the plan as <paramref name="premount"/> says (<see cref="MountedPages"/>).</summary>
    public AvaloniaPageEngine(AvaloniaHost host, XamlSources sources, int keptPages, PremountOptions premount)
        : this(host, sources, keptPages, premount, TimeProvider.System)
    {
    }

    /// <summary>
    /// The engine, keeping the pages whose commands wait on prompts they opened live for as long as <paramref name="clock"/>
    /// says (<see cref="LivePrompts"/>), when the post that opened the prompt loaded its models in a scope of its own.
    /// </summary>
    public AvaloniaPageEngine(AvaloniaHost host, XamlSources sources, int keptPages, PremountOptions premount, TimeProvider clock)
        : this(host, sources, keptPages, premount, clock, LivePrompts.DefaultMost)
    {
    }

    internal AvaloniaPageEngine(AvaloniaHost host, XamlSources sources, int keptPages, PremountOptions premount, TimeProvider clock, int livePrompts)
    {
        _host = host;
        _sources = sources;
        _kept = new Incremental.KeptPages(sources, keptPages);
        _mounted = new MountedPages(premount ?? PremountOptions.None);
        _live = new LivePrompts(clock, () => _ = BackgroundWork.RunAsync(() => _host.InvokeAsync(() => { _live!.Expire(); return true; }, CancellationToken.None)), livePrompts);
    }

    public async ValueTask<CompiledPage> RenderAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
        await _host.InvokeAsync(page.Route, () => _held.While(() => WithPage(page, models, theme, (window, root) => WithViewError(page, theme, error => VerifiedPlans.Compile(window, root, models, error)))), cancellationToken);

    public async ValueTask<CompiledPage> AnswerAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
        await _host.InvokeAsync(page.Route, () => _held.While(() => _kept.Answer(page, models, theme, design: false)), cancellationToken);

    public async ValueTask<CompiledPage> DesignAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
        await _host.InvokeAsync(page.Route, () => _held.While(() => _kept.Answer(page, models, theme, design: true)), cancellationToken);

    public async ValueTask<PostOutcome> PostAsync(
        PageDefinition page,
        ImmutableArray<object?> models,
        ImmutableDictionary<string, string> form,
        ImmutableArray<PostedFile> files,
        string theme,
        CancellationToken cancellationToken) =>
        await PostAsync(page, models, form, files, theme, planAnswers: false, cancellationToken);

    public async ValueTask<PostOutcome> PostAsync(PageDefinition page, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, bool planAnswers, CancellationToken cancellationToken) =>
        await PostAsync(page, models, form, files, theme, planAnswers, static () => false, cancellationToken);

    public async ValueTask<PostOutcome> PostAsync(PageDefinition page, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, bool planAnswers, Func<bool> leaves, CancellationToken cancellationToken)
    {
        if (!page.Views.IsEmpty)
        {
            return await _host.InvokeAsync(page.Route, () => _live.PostAsync(page.Route, theme, new PostedForm(form, files), models, planAnswers, leaves, () => PageWindows.Mount(() => PageComposer.Compose(_sources, page, models), theme)), cancellationToken);
        }

        var blank = () => PageComposer.Chain([.. page.Sources.Select(source => (Func<Control>)(() => _sources.Load(source)))], []);
        return await MountedAsync(page.Route, blank, theme, () => _host.InvokeAsync(page.Route, () => _live.PostAsync(
            page.Route,
            theme,
            new PostedForm(form, files),
            models,
            planAnswers,
            leaves,
            () => Mount(page.Route, () => PageComposer.Compose(_sources, page, models), models, theme)), cancellationToken));
    }

    /// <summary>How many pages the engine keeps mounted ahead of posts now (<see cref="MountedPages"/>); read on the engine's thread.</summary>
    internal int MountedCount => _mounted.Count;

    /// <summary>How many pages stay realized now with their commands waiting on prompts (<see cref="LivePrompts"/>); read on the engine's thread.</summary>
    internal int LivePromptCount => _live.Count;

    /// <summary>How many posts took a page mounted ahead (<see cref="MountedPages"/>); read on the engine's thread.</summary>
    internal int MountedTaken => _mounted.Taken;

    /// <summary>How many pages the engine keeps mounted ahead for a key (a route, or a page's XAML) and theme now; read on the engine's thread.</summary>
    internal int MountedFor(string key, string theme) => _mounted.CountFor(key, theme);

    /// <summary>
    /// The page a post off the plan runs on: one kept mounted for its key and theme with the post's models bound, or one
    /// mounted now; either way the next one is mounted once this post is answered, when the options keep any for the key.
    /// </summary>
    private (Window Window, Control Root) Mount(string key, Func<Control> fresh, ImmutableArray<object?> models, string theme)
    {
        if (_mounted.Take(key, theme) is not { } page)
        {
            return PageWindows.Mount(fresh, theme);
        }

        page.Bind(models);
        return (page.Window, page.Root);
    }

    /// <summary>
    /// Answers a post, then mounts the pages kept for its key as background work: after the answer, so a page mounted
    /// ahead is never attached while the post's commands run, which would find it where they look for their own page, and
    /// outside the post's flow, so the page another visitor takes carries nothing of this one's (<see cref="NeutralFlow"/>).
    /// </summary>
    private async Task<PostOutcome> MountedAsync(string key, Func<ImmutableArray<Control>> blank, string theme, Func<Task<PostOutcome>> post)
    {
        try
        {
            return await post();
        }
        finally
        {
            if (_mounted.Options.For(key) > 0)
            {
                NeutralFlow.Start(() => _ = BackgroundWork.RunAsync(() => _host.InvokeAsync(key, () => Fill(key, blank, theme), CancellationToken.None)));
            }
        }
    }

    /// <summary>Mounts the pages kept for a key after a post took one; a page that fails to mount is left to the next post, which mounts its own.</summary>
    private bool Fill(string key, Func<ImmutableArray<Control>> blank, string theme)
    {
        try
        {
            _mounted.Fill(key, theme, blank);
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return false;
        }
    }

    /// <summary>Avalonia runs on the engine's thread once the engine exists.</summary>
    public bool OwnsCommands => true;

    /// <summary>How the engine rendered the last development answer of a page it keeps (<see cref="Incremental.KeptPages"/>).</summary>
    internal Incremental.DesignRender? LastDesign => _kept.Last;

    /// <summary>The windows of the pages the engine keeps now (<see cref="Incremental.KeptPages"/>).</summary>
    internal ImmutableArray<Window> KeptWindows => _kept.Windows;

    public async ValueTask<CompiledPage> RenderXamlAsync(string xaml, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
        await _host.InvokeAsync(() => _held.While(() => PageWindows.With(() => PageComposer.Compose([() => _sources.Parse(xaml)], models), theme, (window, root) => VerifiedPlans.Compile(window, root, models, null))), cancellationToken);

    public async ValueTask<PostOutcome> PostXamlAsync(string xaml, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, CancellationToken cancellationToken, bool planAnswers = false, Func<bool>? leaves = null) =>
        await MountedAsync(xaml, () => PageComposer.Chain([() => _sources.Parse(xaml)], []), theme, () => _host.InvokeAsync(() => _live.PostAsync(xaml, theme, new PostedForm(form, files), models, planAnswers, leaves, () => Mount(xaml, () => PageComposer.Compose([() => _sources.Parse(xaml)], models), models, theme)), cancellationToken));

    public async ValueTask<PageCapture> CaptureAsync(PageDefinition page, ImmutableArray<object?> models, CaptureOptions options, CancellationToken cancellationToken) =>
        await _host.InvokeAsync(page.Route, () => PageCaptures.With(clock => PageWindows.With(() => PageComposer.Compose(_sources, page, models), options.Theme, (window, _) => PageCaptures.Capture(window, options, clock), clock.Attach)), cancellationToken);

    public async ValueTask<PageCapture> CaptureXamlAsync(string xaml, ImmutableArray<object?> models, CaptureOptions options, CancellationToken cancellationToken) =>
        await _host.InvokeAsync(() => PageCaptures.With(clock => PageWindows.With(() => PageComposer.Compose([() => _sources.Parse(xaml)], models), options.Theme, (window, _) => PageCaptures.Capture(window, options, clock), clock.Attach)), cancellationToken);

    public async ValueTask<XamlError?> ReloadAsync(string source, string xaml, CancellationToken cancellationToken) =>
        await _host.InvokeAsync(() => Reload(source, xaml), cancellationToken);

    /// <summary>Whether <paramref name="xaml"/> parses, on the engine's thread, without showing it anywhere; the failure with its position when it does not.</summary>
    public async ValueTask<XamlError?> ParseAsync(string xaml, CancellationToken cancellationToken) =>
        await _host.InvokeAsync(() => Parse(xaml), cancellationToken);

    private XamlError? Parse(string xaml)
    {
        try
        {
            _sources.ParseAny(xaml);
            return null;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return XamlErrors.Of(error, xaml);
        }
    }

    public async ValueTask InvokeAsync(Action action, CancellationToken cancellationToken) =>
        await await _host.InvokeAsync(() => _held.ApplyAsync(action), cancellationToken);

    public async ValueTask<T> LoadAsync<T>(PageDefinition page, Func<ValueTask<T>> load, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(load);
        return await _host.InvokeAsync(page.Route, () => load().AsTask(), cancellationToken);
    }

    public async ValueTask DrainedAsync(CancellationToken cancellationToken) =>
        await _host.DrainedAsync(static () => true, cancellationToken);

    public async ValueTask<T> DispatchAsync<T>(Func<T> action, CancellationToken cancellationToken) =>
        await _host.InvokeAsync(action, cancellationToken);

    private XamlError? Reload(string source, string xaml)
    {
        if (_sources.IsCurrent(source, xaml))
        {
            return null;
        }

        if (_sources.Reload(source, xaml) is { } failure)
        {
            return failure;
        }

        _kept.Reloaded(source, xaml);
        _mounted.Clear();
        if (XamlSources.Restyles(xaml))
        {
            ThemeLooks.Clear();
            MarkLooks.Clear();
            Html.Writers.TipWriters.Clear();
            StyleContext.Clear();
        }

        return null;
    }

    private T WithPage<T>(PageDefinition page, ImmutableArray<object?> models, string theme, Func<Window, Control, T> body) =>
        PageWindows.With(() => PageComposer.Compose(_sources, page, models), theme, body);

    /// <summary>Shows the view error template in a window of its own while a page with views is compiled, for its plan's error bodies.</summary>
    private T WithViewError<T>(PageDefinition page, string theme, Func<Control?, T> body)
    {
        if (page.Views.IsEmpty)
        {
            return body(null);
        }

        var error = PageComposer.ViewError(_sources, page);
        var (window, root) = PageWindows.Mount(() => error, theme);
        try
        {
            PageWindows.Settle(window);
            return body(root);
        }
        finally
        {
            PageWindows.Unmount(window, root);
        }
    }
}

using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Hosting;

/// <summary>The engine with a count of the posts it answered, and of those it answered outside background work.</summary>
internal sealed class CountingEngine(IPageEngine inner) : IPageEngine
{
    private int _posts;
    private int _foreground;

    public int Posts => Volatile.Read(ref _posts);

    public int ForegroundPosts => Volatile.Read(ref _foreground);

    public bool OwnsCommands => inner.OwnsCommands;

    public bool RunsCommands => inner.RunsCommands;

    public ValueTask<CompiledPage> RenderAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
        inner.RenderAsync(page, models, theme, cancellationToken);

    public ValueTask<CompiledPage> AnswerAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
        inner.AnswerAsync(page, models, theme, cancellationToken);

    public ValueTask<PostOutcome> PostAsync(PageDefinition page, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, CancellationToken cancellationToken)
    {
        Count();
        return inner.PostAsync(page, models, form, files, theme, cancellationToken);
    }

    public ValueTask<PostOutcome> PostAsync(PageDefinition page, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, bool planAnswers, CancellationToken cancellationToken)
    {
        Count();
        return inner.PostAsync(page, models, form, files, theme, planAnswers, cancellationToken);
    }

    private void Count()
    {
        Interlocked.Increment(ref _posts);
        if (!BackgroundWork.IsRunning)
        {
            Interlocked.Increment(ref _foreground);
        }
    }
}

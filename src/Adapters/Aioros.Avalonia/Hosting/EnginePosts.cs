using System.Collections.Immutable;
using Aioros.Avalonia.Forms;
using Aioros.Avalonia.Html;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// A post the engine binds and runs on its thread: the page is realized, the form bound and its command run, then the
/// page is written again with the prompts or notices the command left open, or, when the page's plan answers and the
/// post left none, not written at all: the plan writes the answer from the models the command left, unless its code chose a
/// theme on the application, the window or a theme scope, which no model holds (ENGINE-991, ENGINE-992). A post whose command
/// asked for another page (<c>leaves</c>) is not written either: its answer is a redirect. A page whose command waits on
/// a prompt it opened stays realized when <c>keep</c> names it (<see cref="LivePrompts"/>).
/// </summary>
internal static class EnginePosts
{
    public static Task<PostOutcome> PostAsync(Func<Control> compose, ImmutableArray<object?> models, PostedForm form, string theme, bool planAnswers = false, Func<bool>? leaves = null) =>
        PostAsync(() => PageWindows.Mount(compose, theme), models, form, planAnswers, leaves);

    /// <summary>
    /// The post on the page <paramref name="mount"/> gives, mounted for it or kept mounted ahead of it with the post's models
    /// bound; a page whose command waits on a prompt it opened stays mounted when <paramref name="keep"/> names it.
    /// </summary>
    public static async Task<PostOutcome> PostAsync(Func<(Window Window, Control Root)> mount, ImmutableArray<object?> models, PostedForm form, bool planAnswers, Func<bool>? leaves, Func<LivePage, string?>? keep = null)
    {
        var (window, root) = mount();
        LivePage? page = null;
        try
        {
            PageWindows.Settle(window);
            Realization.Realize(window);
            page = new LivePage(window, root, models, Prompts.Watch(window));
            var watched = ChosenThemes.Watch(window);
            var scopes = Events.ControlEffects.Scopes(root);
            var copy = Events.WebClipboard.Watch();
            PostStatus status;
            string? theme;
            bool scoped;
            try
            {
                Html.Panels.IntoView.Show(window);
                status = await FormBinder.ApplyAsync(window, root, models, form, page.Prompts);
                await PostClock.SettledAsync();
                Html.Panels.IntoView.Run(window);
            }
            finally
            {
                theme = ChosenThemes.Taken(window, watched);
                scoped = Events.ControlEffects.RecordScopes(root, scopes);
            }

            PageCultures.Following?.Adopt();
            ListWindows.Grow();
            return Answer(page, status, planAnswers && theme is null && !scoped, leaves, keep) with { Theme = theme, Copied = await copy.TextAsync() };
        }
        finally
        {
            if (page?.Prompts.Live is null)
            {
                PageWindows.Unmount(window, root);
            }
        }
    }

    /// <summary>The answer of a page a post ran on: nothing for an error, a redirect or a page the plan writes, otherwise its render with what the post left open.</summary>
    public static PostOutcome Answer(LivePage page, PostStatus status, bool planAnswers, Func<bool>? leaves, Func<LivePage, string?>? keep)
    {
        if (status != PostStatus.Rendered || leaves?.Invoke() == true)
        {
            return new PostOutcome(status, null);
        }

        var (window, prompts) = (page.Window, page.Prompts);
        PageWindows.Settle(window);
        var shown = prompts.Shown();
        if (!shown.IsEmpty)
        {
            Realization.LayOut(window);
            shown = prompts.Shown();
        }

        if (planAnswers && shown.IsEmpty && !Html.Panels.IntoView.Requested(window) && !Forms.FlyoutPosts.KeptIn(window))
        {
            return new PostOutcome(status, null);
        }

        if (prompts.Live is null && prompts.Running is { IsCompleted: false } && prompts.Opened() && keep?.Invoke(page) is { } live)
        {
            prompts.Live = live;
            shown = prompts.Shown();
        }

        return new PostOutcome(status, HtmlCompiler.Compile(window, page.Root, page.Models, planning: false, overlays: shown)) { Shows = !shown.IsEmpty || Html.Panels.IntoView.Requested(window) || Forms.FlyoutPosts.KeptIn(window) };
    }
}

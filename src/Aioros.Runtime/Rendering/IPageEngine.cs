using System.Collections.Immutable;
using Aioros.Pages;

namespace Aioros.Runtime.Rendering;

public interface IPageEngine
{
    ValueTask<CompiledPage> RenderAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken);

    /// <summary>
    /// Renders the page to answer one request and nothing more: it does not try to compile a plan, so the page it returns
    /// is never reusable. By default, <see cref="RenderAsync"/>.
    /// </summary>
    ValueTask<CompiledPage> AnswerAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
        RenderAsync(page, models, theme, cancellationToken);

    /// <summary>
    /// Renders the page to answer a design request (<c>X-Aioros-Design</c>, development only) as
    /// <see cref="AnswerAsync"/> does, its elements marked with their place in the app's XAML
    /// (<c>data-aioros-src</c>) where the engine knows it. By default, <see cref="AnswerAsync"/>.
    /// </summary>
    ValueTask<CompiledPage> DesignAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
        AnswerAsync(page, models, theme, cancellationToken);

    ValueTask<PostOutcome> PostAsync(
        PageDefinition page,
        ImmutableArray<object?> models,
        ImmutableDictionary<string, string> form,
        ImmutableArray<PostedFile> files,
        string theme,
        CancellationToken cancellationToken);

    /// <summary>
    /// Binds and runs a post as <see cref="PostAsync(PageDefinition, ImmutableArray{object?}, ImmutableDictionary{string, string}, ImmutableArray{PostedFile}, string, CancellationToken)"/>
    /// does, leaving its answer to the page's plan when <paramref name="planAnswers"/> holds: the outcome then carries no
    /// page, unless the post left a prompt only the engine's render shows. By default the engine writes every answer.
    /// </summary>
    ValueTask<PostOutcome> PostAsync(PageDefinition page, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, bool planAnswers, CancellationToken cancellationToken) =>
        PostAsync(page, models, form, files, theme, cancellationToken);

    /// <summary>
    /// Binds and runs a post as <see cref="PostAsync(PageDefinition, ImmutableArray{object?}, ImmutableDictionary{string, string}, ImmutableArray{PostedFile}, string, bool, CancellationToken)"/>
    /// does, and writes no page at all when <paramref name="leaves"/> holds once its command ran: the command asked for
    /// another page, so the answer is a redirect and a render of this one would be thrown away. By default
    /// <paramref name="leaves"/> is not asked.
    /// </summary>
    ValueTask<PostOutcome> PostAsync(PageDefinition page, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, bool planAnswers, Func<bool> leaves, CancellationToken cancellationToken) =>
        PostAsync(page, models, form, files, theme, planAnswers, cancellationToken);

    /// <summary>
    /// Whether the engine runs Avalonia in this process now, so a post's command runs through the engine, on Avalonia's
    /// thread: what a command creates or touches there (an overlay dialog host, a window, a notification manager) belongs
    /// to that thread, and only the engine shows the prompt a command opens. By default, never: the plan runs commands.
    /// </summary>
    bool OwnsCommands => false;

    /// <summary>
    /// Whether a post's command can run through the engine, started for it when it does not run yet: an engine that can
    /// run Avalonia in this process (one started on demand in production) can, so a command the generator did not find
    /// runs on any thread (<c>AnywhereCommands</c>) is run there; one that cannot (no Avalonia, a Native AOT build) leaves
    /// every command to the plan. By default, whenever the engine owns commands.
    /// </summary>
    bool RunsCommands => OwnsCommands;
}

public sealed record CompiledPage(RenderPlan Plan, string Css, string Background, string Foreground, bool Reusable, string? Failure = null)
{
    /// <summary>Where in the XAML the element that made the plan fail is, when its position is known.</summary>
    public SourcePosition? FailureAt { get; init; }

    /// <summary>Whether the page holds a file input, so its form posts as <c>multipart/form-data</c>.</summary>
    public bool Uploads { get; init; }

    /// <summary>
    /// Whether the page's window holds a notification manager, whose cards a control may show from the models a command
    /// changes without the command touching Avalonia (a toaster watching a bound collection): only the engine writes them,
    /// so a post pressing a command on such a page runs on the engine.
    /// </summary>
    public bool Notices { get; init; }

    /// <summary>What the page's author should know about its plan, though it works (<c>AIOROS033</c>).</summary>
    public ImmutableArray<string> Warnings { get; init; } = [];

    /// <summary>
    /// Every reason the plan could not be kept, each with its place in the XAML when it is known, in the order the page was
    /// written: <see cref="Failure"/> is the first, and the rest let the author fix them all at once.
    /// </summary>
    public ImmutableArray<PlanFailure> Failures { get; init; } = [];
}

/// <summary>A reason a page's plan could not be kept, and where in the XAML the element it names is, when it is known.</summary>
public sealed record PlanFailure(string Reason, SourcePosition? At)
{
    /// <summary>The reason led by its position, as a diagnostic leads with it (<c>Pages/Page.axaml(12,6): </c>).</summary>
    public override string ToString() => At is null ? Reason : At + ": " + Reason;
}

/// <summary>
/// A file a post carries for a field: the field's name in the form, the file's name and content type as the browser
/// sent them, its length, and the temporary file on disk that holds its content until the post is answered.
/// </summary>
public sealed record PostedFile(string Field, string Name, string ContentType, long Length, string Path);

public enum PostStatus
{
    Rendered,
    BadRequest,
    Conflict,

    /// <summary>The post names a list item that is no longer where the page wrote it: nothing was bound and the page is sent anew.</summary>
    Stale,
}

public sealed record PostOutcome(PostStatus Status, CompiledPage? Page)
{
    /// <summary>
    /// Whether the answer shows what the post left for the user and only its own render holds: a prompt its command waits
    /// on, a notice it showed, an element its code brought into view (ENGINE-601), or a flyout it kept open (NAVIGATION-98). Such an answer is written as
    /// rendered, never revalidated.
    /// </summary>
    public bool Shows { get; init; }

    /// <summary>
    /// The models the post ran on when they are not the ones it was given: a live prompt's step resumes its command on the
    /// models it opened the prompt with, which the page is then written and sealed from. Default when the post ran on its own.
    /// </summary>
    public ImmutableArray<object?> Models { get; init; }

    /// <summary>
    /// The theme the page's code chose while the post ran (<c>light</c>, <c>dark</c> or <c>system</c>), set on the
    /// application as a desktop app sets it, which the answer is written in and the web target keeps as the visitor's; null
    /// when it chose none (ENGINE-581).
    /// </summary>
    public string? Theme { get; init; }

    /// <summary>
    /// The text the page's code put on the clipboard while the post ran (<c>TopLevel.Clipboard.SetTextAsync</c>), which
    /// the web target hands the visitor's browser to copy as the desktop copies it; null when it copied nothing (ENGINE-782).
    /// </summary>
    public string? Copied { get; init; }
}

/// <summary>A position in an app's XAML: the file relative to the project (<c>Pages/inbox/Page.axaml</c>), the line and the column, from 1.</summary>
public sealed record SourcePosition(string Source, int Line, int Column)
{
    /// <summary>The position as MSBuild and the IDEs read it in a diagnostic: <c>Pages/inbox/Page.axaml(15,6)</c>.</summary>
    public override string ToString() => $"{Source}({Line},{Column})";
}

using System.Collections.Immutable;
using Aioros.Avalonia.Hosting;
using Aioros.Pages;

namespace Aioros.Targets.Desktop.Design;

/// <summary>What a renderer shows: the app's sources, services and pages, its project folder, and where it writes frames.</summary>
public sealed record RendererApp(
    XamlSources Sources,
    IServiceProvider Services,
    ImmutableArray<PageDefinition> Pages,
    PageDefinition? NotFound,
    PageDefinition? Error,
    string? ProjectDirectory,
    string FramesDirectory);

/// <summary>A view a tool asks for: its name, path, size, and optionally its theme and scenario.</summary>
public sealed record ViewRequest(string Id, string Path, int Width, int Height, string? Theme = null, string? Scenario = null, string? User = null, string? Source = null);

/// <summary>An input on a view, in the view's pixels: <c>move</c>, <c>down</c>, <c>up</c>, <c>click</c>, <c>wheel</c>, <c>key</c> or <c>text</c>.</summary>
public sealed record ViewInput(string Kind, double X = 0, double Y = 0, double DeltaX = 0, double DeltaY = 0, string? Key = null, string? Text = null);

/// <summary>A renderer's answer: none refused, or the refusal's code and message, and an edit's error with its position.</summary>
public sealed record RendererAnswer(string? Refusal = null, string? Message = null, int? Line = null, int? Column = null)
{
    public static RendererAnswer Ok { get; } = new();

    public bool Refused => Refusal is not null;

    public static RendererAnswer Refuse(string code, string message) => new(code, message);
}

/// <summary>A frame a view wrote to its ring.</summary>
public sealed record FrameWritten(string View, long Sequence, int Width, int Height);

/// <summary>The clock a view's frames follow while it is awake.</summary>
public interface IFrameClock
{
    ValueTask NextAsync(CancellationToken cancellationToken);
}

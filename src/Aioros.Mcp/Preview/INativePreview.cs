using Aioros.Mcp.Editing;

namespace Aioros.Mcp.Preview;

/// <summary>The app's native renderer beside its web preview: it shows a pushed source and captures the previewed path.</summary>
public interface INativePreview
{
    /// <summary>Whether the renderer runs.</summary>
    bool Running { get; }

    /// <summary>Shows a source's text in the renderer and, when asked and the text parses, captures <paramref name="path"/> as a PNG.</summary>
    ValueTask<NativeShown> ShowAsync(string source, string xaml, string path, bool frame, CancellationToken cancellationToken);
}

/// <summary>What the native renderer answered: the text's error, and the captured frame.</summary>
public sealed record NativeShown(DraftError? Error, byte[]? Png);

namespace Aioros.Runtime.Design;

/// <summary>
/// Shows sources' texts in the running app without saving them, for a tool that edits XAML in memory: a design tool or an
/// agent's MCP server. Registered in development only.
/// </summary>
public interface IDesignFeed
{
    /// <summary>Shows <paramref name="xaml"/> as the text of <paramref name="source"/>, a path relative to the project, keeping the last valid text when it fails.</summary>
    ValueTask<DesignShown> ShowAsync(string source, string xaml, CancellationToken cancellationToken);

    /// <summary>Shows the text of <paramref name="source"/>'s file on disk again.</summary>
    ValueTask<DesignShown> RevertAsync(string source, CancellationToken cancellationToken);

    /// <summary>Whether <paramref name="xaml"/> parses, with the failure and its position when it does not.</summary>
    ValueTask<DesignError?> ParseAsync(string xaml, CancellationToken cancellationToken);

    /// <summary>The text <paramref name="source"/> shows now, a tool's draft or its file's text fed over the build, or <see langword="null"/> when the build's text stands.</summary>
    string? ShownText(string source) => null;
}

/// <summary>Why a source could not be shown at all, before its text was tried.</summary>
public enum DesignRefusal
{
    None,

    /// <summary>The source is not one the engine reads its shown text from (a style file, a resource dictionary, a component).</summary>
    NotLive,

    /// <summary>The source leaves the project's folder.</summary>
    OutsideProject,

    /// <summary>The source's file does not exist.</summary>
    UnknownSource,
}

/// <summary>A failure of a text to load, with its position when the loader knows it (lines and columns from 1).</summary>
public sealed record DesignError(string Message, int? Line, int? Column);

/// <summary>What became of a shown text: refused, failed with its error (the last valid text stays), or applied.</summary>
public sealed record DesignShown(DesignRefusal Refusal, DesignError? Error = null, bool Restyled = false)
{
    public bool Applied => Refusal == DesignRefusal.None && Error is null;
}

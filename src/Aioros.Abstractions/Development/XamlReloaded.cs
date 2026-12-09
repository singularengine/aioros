namespace Aioros.Development;

public sealed record XamlReloaded(string Source);

/// <summary>A saved source that did not load: the loader's message and the line and column it names, counted from 1, when it names them.</summary>
public sealed record XamlReloadFailed(string Source, string Message, int? Line = null, int? Column = null);

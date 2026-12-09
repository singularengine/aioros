namespace Aioros.Avalonia.Hosting;

/// <summary>Why XAML did not load: the loader's message and the line and column it names, counted from 1, when it names them.</summary>
public sealed record XamlError(string Message, int? Line, int? Column);

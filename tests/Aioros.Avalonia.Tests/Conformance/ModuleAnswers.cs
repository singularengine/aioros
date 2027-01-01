namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>
/// How the harness answers the framework's modules: whether it serves a module's request (<see cref="Answer"/>, awaited
/// before the request is answered) and what it does as it starts waiting for the page's modules (<see cref="Reading"/>).
/// Served at once by default; a test refuses or holds a module with them.
/// </summary>
internal sealed class ModuleAnswers
{
    public Func<string, Task<bool>> Answer { get; init; } = static _ => Task.FromResult(true);

    public Action Reading { get; init; } = static () => { };
}

using Avalonia;

namespace Aioros.Avalonia.Tests.Models;

public sealed record LoadTrace(string Name, IList<Point> Line);

public sealed class LoadBoard
{
    public IReadOnlyList<LoadTrace> Traces { get; init; } = [];
}

public sealed record RawTrace(string Name, Points Line);

public sealed class RawBoard
{
    public IReadOnlyList<RawTrace> Traces { get; init; } = [];
}

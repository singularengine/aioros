namespace Aioros.Avalonia.Tests.Models;

public sealed class NestedTurn(string id, bool fromAgent, params object[] parts)
{
    public string Id { get; } = id;

    public bool FromAgent { get; } = fromAgent;

    public IReadOnlyList<object> Parts { get; } = parts;
}

public sealed class NestedText(string text)
{
    public string Text { get; } = text;
}

public sealed class NestedTool(string verb)
{
    public string Verb { get; } = verb;

    public bool IsOpen { get; set; }
}

public sealed class NestedTurns(params NestedTurn[] turns)
{
    public IReadOnlyList<NestedTurn> Turns { get; } = turns;

    /// <summary>A turn with text only and a turn with a text and this many tool parts.</summary>
    public static NestedTurns With(int tools) =>
        new(new NestedTurn("a", true, new NestedText("hi")), new NestedTurn("b", true, [new NestedText("x"), .. Enumerable.Range(0, tools).Select(static tool => new NestedTool("Ran " + tool))]));

    /// <summary>A question, whose parts are hidden, before a turn with a text and this many tool parts.</summary>
    public static NestedTurns AfterAQuestion(int tools) =>
        new(new NestedTurn("q", false), new NestedTurn("b", true, [new NestedText("x"), .. Enumerable.Range(0, tools).Select(static tool => new NestedTool("Ran " + tool))]));

    public IEnumerable<bool> Opened => Turns.SelectMany(static turn => turn.Parts).OfType<NestedTool>().Select(static tool => tool.IsOpen);
}

public sealed record Parcel(bool Express, string Label);

public sealed class Delivery(Parcel? parcel)
{
    public Parcel? Parcel { get; } = parcel;
}

public sealed record ChartFace(IList<global::Avalonia.Point> Points, string Tip);

public sealed record Mark(string Text, double X, double Y);

public sealed class ChartSheet(IReadOnlyList<ChartFace> facets, IReadOnlyList<Mark> marks)
{
    public IReadOnlyList<ChartFace> Facets { get; } = facets;

    public IReadOnlyList<Mark> Marks { get; } = marks;
}

public sealed class ChartBoard(ChartSheet? layer)
{
    public ChartSheet? ChartSheet { get; } = layer;

    public IReadOnlyList<string> Legend { get; } = ["Direct", "Partner"];

    public static ChartBoard Drawn() => new(new ChartSheet([new ChartFace([new(0, 300), new(420, 200), new(420, 330), new(0, 330)], "Direct")], [new Mark("W1", 2, 310), new Mark("W4", 110, 320)]));
}

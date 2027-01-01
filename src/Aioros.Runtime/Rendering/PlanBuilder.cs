using System.Collections.Immutable;
using System.Text;

namespace Aioros.Runtime.Rendering;

public sealed class PlanBuilder
{
    private readonly Stack<ImmutableArray<IPlanNode>.Builder> _scopes = new([ImmutableArray.CreateBuilder<IPlanNode>()]);
    private readonly StringBuilder _literal = new();
    private string? _pending;
    private bool _apart;

    /// <summary>Adds literal text; a text alone between two nodes becomes its literal node as it is, without a copy.</summary>
    public void Literal(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (_apart)
        {
            Flush();
        }

        if (_pending is null && _literal.Length == 0)
        {
            _pending = text;
            return;
        }

        Literal(text.AsSpan());
    }

    public void Literal(ReadOnlySpan<char> text)
    {
        if (_apart)
        {
            Flush();
        }

        if (_pending is not null)
        {
            _literal.Append(_pending);
            _pending = null;
        }

        _literal.Append(text);
    }

    /// <summary>
    /// Adds literal text as a node of its own, without copying it into the text before it: for a render no plan is kept
    /// from, where two literal nodes write what one would.
    /// </summary>
    public void LiteralApart(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        Flush();
        (_pending, _apart) = (text, true);
    }

    public void Add(IPlanNode node)
    {
        Flush();
        _scopes.Peek().Add(node);
    }

    public void Begin()
    {
        Flush();
        _scopes.Push(ImmutableArray.CreateBuilder<IPlanNode>());
    }

    public ImmutableArray<IPlanNode> End()
    {
        Flush();
        return _scopes.Pop().ToImmutable();
    }

    /// <summary>Ends the literal text written so far as a node of its own and gives how many top-level nodes there are, or -1 inside a scope.</summary>
    public int Cut()
    {
        Flush();
        return _scopes.Count == 1 ? _scopes.Peek().Count : -1;
    }

    public ImmutableArray<IPlanNode> Build()
    {
        Flush();
        return _scopes.Peek().ToImmutable();
    }

    /// <summary>Where the text and nodes added from now on start, for <see cref="Rewrite"/>: the scope, its node count and the literal text pending.</summary>
    public (int Depth, int Count, int Offset) Mark() => (_scopes.Count, _scopes.Peek().Count, _pending?.Length ?? _literal.Length);

    /// <summary>
    /// Rewrites the literal text added since <paramref name="mark"/> in the same scope, the text pending included; how many
    /// literals changed, or -1 when the scope is no longer the one marked.
    /// </summary>
    public int Rewrite((int Depth, int Count, int Offset) mark, Func<string, string> rewrite)
    {
        ArgumentNullException.ThrowIfNull(rewrite);
        if (_scopes.Count != mark.Depth)
        {
            return -1;
        }

        var nodes = _scopes.Peek();
        var changed = 0;
        for (var index = mark.Count; index < nodes.Count; index++)
        {
            if (nodes[index] is LiteralNode literal && Rewritten(literal.Text, index == mark.Count ? mark.Offset : 0, rewrite) is { } text)
            {
                nodes[index] = new LiteralNode(text);
                changed++;
            }
        }

        var from = nodes.Count == mark.Count ? mark.Offset : 0;
        if (_pending is not null && Rewritten(_pending, from, rewrite) is { } pending)
        {
            _pending = pending;
            changed++;
        }
        else if (_literal.Length > 0 && Rewritten(_literal.ToString(), from, rewrite) is { } literalText)
        {
            _literal.Clear().Append(literalText);
            changed++;
        }

        return changed;
    }

    /// <summary>
    /// Takes back the text and nodes added since <paramref name="mark"/> in the same scope, the literal text pending
    /// included, to be added again around what is written into them; none when the scope is no longer the one marked.
    /// </summary>
    public ImmutableArray<IPlanNode>? Detach((int Depth, int Count, int Offset) mark)
    {
        if (_scopes.Count != mark.Depth)
        {
            return null;
        }

        Flush();
        var nodes = _scopes.Peek();
        var taken = ImmutableArray.CreateBuilder<IPlanNode>();
        for (var index = mark.Count; index < nodes.Count; index++)
        {
            taken.Add(nodes[index]);
        }

        while (nodes.Count > mark.Count)
        {
            nodes.RemoveAt(nodes.Count - 1);
        }

        if (mark.Offset > 0 && taken.Count > 0 && taken[0] is LiteralNode first)
        {
            nodes.Add(new LiteralNode(first.Text[..mark.Offset]));
            taken.RemoveAt(0);
            if (first.Text.Length > mark.Offset)
            {
                taken.Insert(0, new LiteralNode(first.Text[mark.Offset..]));
            }
        }

        return taken.ToImmutable();
    }

    private static string? Rewritten(string text, int from, Func<string, string> rewrite)
    {
        if (from >= text.Length)
        {
            return null;
        }

        var tail = rewrite(text[from..]);
        return string.Equals(tail, text[from..], StringComparison.Ordinal) ? null : text[..from] + tail;
    }

    private void Flush()
    {
        if (_pending is not null)
        {
            _scopes.Peek().Add(new LiteralNode(_pending));
            (_pending, _apart) = (null, false);
            return;
        }

        if (_literal.Length == 0)
        {
            return;
        }

        _scopes.Peek().Add(new LiteralNode(_literal.ToString()));
        _literal.Clear();
    }
}

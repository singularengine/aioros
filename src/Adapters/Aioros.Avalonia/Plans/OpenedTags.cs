using System.Collections.Immutable;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Plans;

/// <summary>Where the first element a run of plan nodes opens takes inline declarations: before its own style's closing quote, or before the end of its tag.</summary>
internal static class OpenedTags
{
    public static (int Node, int At, bool Own)? StyleAt(ImmutableArray<IPlanNode> nodes)
    {
        var scan = new Scan();
        for (var node = 0; node < nodes.Length; node++)
        {
            if (nodes[node] is LiteralNode { Text: var text } && scan.Find(text) is { } at)
            {
                return (node, at.At, at.Own);
            }
        }

        return null;
    }

    /// <summary>The state of the scan across the literals of the first tag, whose attribute values a slot may split.</summary>
    private sealed class Scan
    {
        private bool _opened;
        private char _quote;
        private bool _styled;

        public (int At, bool Own)? Find(string text)
        {
            for (var index = 0; index < text.Length; index++)
            {
                if (Step(text, index) is { } at)
                {
                    return at;
                }
            }

            return null;
        }

        private (int At, bool Own)? Step(string text, int index)
        {
            var letter = text[index];
            if (!_opened)
            {
                _opened = letter == '<' && index + 1 < text.Length && char.IsAsciiLetter(text[index + 1]);
                return null;
            }

            if (_quote != '\0')
            {
                return Quoted(letter, index);
            }

            if (letter is '"' or '\'')
            {
                (_quote, _styled) = (letter, Styles(text, index));
                return null;
            }

            return letter == '>' ? (index > 0 && text[index - 1] == '/' ? index - 1 : index, false) : null;
        }

        private (int At, bool Own)? Quoted(char letter, int index)
        {
            if (letter != _quote)
            {
                return null;
            }

            _quote = '\0';
            return _styled ? (index, true) : null;
        }

        private static bool Styles(string text, int quote) =>
            quote >= 6 && text.AsSpan(quote - 6, 6).SequenceEqual("style=") && (quote == 6 || char.IsWhiteSpace(text[quote - 7]));
    }
}

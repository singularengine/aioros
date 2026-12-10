using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Aioros.Generators.Pages;

internal enum JsonKind
{
    Object,
    Array,
    String,
    Number,
    Boolean,
    Null,
}

/// <summary>A JSON value of a scenarios file with where it starts, so a mismatch is reported at its line and column.</summary>
internal sealed class JsonNode(JsonKind kind, int offset, int line, int column)
{
    public JsonKind Kind { get; } = kind;

    public int Offset { get; } = offset;

    public int Line { get; } = line;

    public int Column { get; } = column;

    public int Length { get; set; } = 1;

    public string Text { get; set; } = string.Empty;

    public List<(JsonNode Name, JsonNode Value)> Members { get; } = [];

    public List<JsonNode> Items { get; } = [];

    public JsonNode? Member(string name)
    {
        foreach (var member in Members)
        {
            if (member.Name.Text == name)
            {
                return member.Value;
            }
        }

        return null;
    }
}

/// <summary>
/// Reads a scenarios file in the generator, which has no JSON library of its own (netstandard2.0, loaded in every IDE):
/// the values with their positions, or the first syntax error with its position.
/// </summary>
internal sealed class ScenarioJson
{
    private readonly string _text;
    private int _offset;
    private int _line;
    private int _lineStart;
    private JsonNode? _error;

    private ScenarioJson(string text) => _text = text;

    public static (JsonNode? Root, JsonNode? Error) Parse(string text)
    {
        var reader = new ScenarioJson(text);
        var root = reader.Value();
        if (root is not null)
        {
            reader.Space();
            if (reader._offset < text.Length)
            {
                reader.Fail("unexpected text after the JSON value");
            }
        }

        return reader._error is { } error ? (null, error) : (root, null);
    }

    private JsonNode? Value()
    {
        Space();
        if (_offset >= _text.Length)
        {
            return Fail("the JSON ends before a value");
        }

        JsonKind? kind = _text[_offset] switch
        {
            '{' => JsonKind.Object,
            '[' => JsonKind.Array,
            '"' => JsonKind.String,
            't' or 'f' => JsonKind.Boolean,
            'n' => JsonKind.Null,
            '-' or (>= '0' and <= '9') => JsonKind.Number,
            _ => null,
        };
        if (kind is null)
        {
            return Fail("'" + _text[_offset] + "' does not start a JSON value");
        }

        var node = Node(kind.Value);
        var read = node.Kind switch
        {
            JsonKind.Object => Object(node),
            JsonKind.Array => Array(node),
            JsonKind.String => String(node),
            JsonKind.Boolean => Word(_text[_offset] == 't' ? "true" : "false"),
            JsonKind.Null => Word("null"),
            _ => Number(),
        };
        node.Length = _offset - node.Offset;
        return read ? node : null;
    }

    private bool Object(JsonNode node)
    {
        _offset++;
        Space();
        if (Peek('}'))
        {
            _offset++;
            return true;
        }

        while (true)
        {
            Space();
            if (!Peek('"'))
            {
                Fail("a member name in double quotes is expected");
                return false;
            }

            var name = Node(JsonKind.String);
            if (!String(name))
            {
                return false;
            }

            name.Length = _offset - name.Offset;
            Space();
            if (!Expect(':') || Value() is not { } value)
            {
                return false;
            }

            node.Members.Add((name, value));
            Space();
            if (Peek(','))
            {
                _offset++;
                continue;
            }

            return Expect('}');
        }
    }

    private bool Array(JsonNode node)
    {
        _offset++;
        Space();
        if (Peek(']'))
        {
            _offset++;
            return true;
        }

        while (true)
        {
            if (Value() is not { } item)
            {
                return false;
            }

            node.Items.Add(item);
            Space();
            if (Peek(','))
            {
                _offset++;
                continue;
            }

            return Expect(']');
        }
    }

    private bool String(JsonNode node)
    {
        _offset++;
        var text = new StringBuilder();
        while (_offset < _text.Length && _text[_offset] != '"')
        {
            if (_text[_offset] == '\n')
            {
                Fail("a string does not end on its line");
                return false;
            }

            if (_text[_offset] == '\\' && _offset + 1 < _text.Length)
            {
                _offset++;
                Escape(text);
            }
            else
            {
                text.Append(_text[_offset]);
            }

            _offset++;
        }

        if (_offset >= _text.Length)
        {
            Fail("a string does not end");
            return false;
        }

        _offset++;
        node.Text = text.ToString();
        return true;
    }

    private void Escape(StringBuilder text)
    {
        if (_text[_offset] == 'u' && _offset + 4 < _text.Length && int.TryParse(_text.Substring(_offset + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
        {
            text.Append((char)code);
            _offset += 4;
            return;
        }

        text.Append(_text[_offset] switch
        {
            'n' => '\n',
            't' => '\t',
            'r' => '\r',
            'b' => '\b',
            'f' => '\f',
            _ => _text[_offset],
        });
    }

    private bool Number()
    {
        var start = _offset;
        while (_offset < _text.Length && (char.IsDigit(_text[_offset]) || _text[_offset] is '-' or '+' or '.' or 'e' or 'E'))
        {
            _offset++;
        }

        if (double.TryParse(_text.Substring(start, _offset - start), NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            return true;
        }

        _offset = start;
        Fail("'" + _text.Substring(start, 1) + "' does not start a valid number");
        return false;
    }

    private bool Word(string word)
    {
        if (_offset + word.Length <= _text.Length && string.CompareOrdinal(_text, _offset, word, 0, word.Length) == 0)
        {
            _offset += word.Length;
            return true;
        }

        Fail("'" + _text[_offset] + "' does not start a JSON value");
        return false;
    }

    private bool Expect(char expected)
    {
        if (Peek(expected))
        {
            _offset++;
            return true;
        }

        Fail(_offset < _text.Length ? "'" + expected + "' is expected, not '" + _text[_offset] + "'" : "'" + expected + "' is expected before the end");
        return false;
    }

    private bool Peek(char expected) => _offset < _text.Length && _text[_offset] == expected;

    private void Space()
    {
        while (_offset < _text.Length && char.IsWhiteSpace(_text[_offset]))
        {
            if (_text[_offset] == '\n')
            {
                _line++;
                _lineStart = _offset + 1;
            }

            _offset++;
        }
    }

    private JsonNode Node(JsonKind kind) => new(kind, _offset, _line, _offset - _lineStart);

    private JsonNode? Fail(string message)
    {
        _error ??= new JsonNode(JsonKind.Null, _offset, _line, _offset - _lineStart) { Text = message };
        return null;
    }
}

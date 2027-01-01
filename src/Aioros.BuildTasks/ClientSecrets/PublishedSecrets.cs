using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// The secrets a client publish would ship: every published text file, whatever its name, is read in bounded chunks and
/// its values, and the base64 runs that decode to text, are matched against the formats of well-known credentials; a
/// JSON file of reasonable size is read as JSON, so that escapes are decoded and keys are seen at every depth, and the
/// client settings' keys are matched against the names of secrets, segment by segment of their configuration path.
/// </summary>
internal static class PublishedSecrets
{
    private const int Chunk = 65536;

    private const int Overlap = 4096;

    /// <summary>The characters kept before each later chunk, more than a name or a connection string's window reads back, so a chunk's first character is never taken for the start of a line.</summary>
    private const int Context = 512;

    private const long JsonLimit = 16 * 1024 * 1024;

    /// <summary>
    /// What was found, in a stable order: the file relative to the publish folder, where, and the key or the kind of value;
    /// the tally, when given, counts the characters handed to the patterns, which bounds the scan's work as each pattern
    /// runs in time linear in what it is handed and each check after a match reads a bounded window.
    /// </summary>
    public static IReadOnlyList<Found> Find(string publish, string settings, SecretAllowances allowances, ScanTally? tally = null)
    {
        var handed = tally ?? new ScanTally();
        var files = Directory.GetFiles(publish, "*", SearchOption.AllDirectories);
        var assemblies = new HashSet<string>(files.Where(file => file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).Select(file => Path.ChangeExtension(file, null)), StringComparer.OrdinalIgnoreCase);
        var found = new List<Found>();
        foreach (var file in files.Where(file => Scanned(file, assemblies)).OrderBy(file => file, StringComparer.Ordinal))
        {
            var relative = Relative(file, publish);
            try
            {
                found.AddRange(Scan(file, relative, string.Equals(relative, settings, StringComparison.OrdinalIgnoreCase), allowances, handed));
            }
            catch (RegexMatchTimeoutException)
            {
                found.Add(new Found(relative, 0, 0, null, null) { Unchecked = true });
            }
        }

        return found;
    }

    private static List<Found> Scan(string file, string relative, bool settings, SecretAllowances allowances, ScanTally tally)
    {
        using var stream = File.OpenRead(file);
        var head = new byte[TextFiles.Block];
        var count = Fill(stream, head);
        if (TextFiles.Encoding(relative, head, count) is not { } encoding)
        {
            return [];
        }

        stream.Position = 0;
        if (stream.Length <= JsonLimit && encoding.GetString(head, 0, count).TrimStart('\uFEFF', ' ', '\t', '\r', '\n') is { Length: > 0 } start && start[0] is '{' or '[')
        {
            var bytes = Utf8(stream, encoding);
            if (Json(bytes) is { } tokens)
            {
                return Tokens(relative, bytes, tokens, settings, allowances, tally);
            }

            stream.Position = 0;
        }

        return Streamed(stream, encoding, relative, allowances, tally);
    }

    private static int Fill(Stream stream, byte[] buffer)
    {
        var total = 0;
        int read;
        while (total < buffer.Length && (read = stream.Read(buffer, total, buffer.Length - total)) > 0)
        {
            total += read;
        }

        return total;
    }

    private static byte[] Utf8(Stream stream, Encoding encoding)
    {
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var bytes = memory.ToArray();
        if (encoding is not UTF8Encoding)
        {
            return Encoding.UTF8.GetBytes(encoding.GetString(bytes).TrimStart('\uFEFF'));
        }

        return bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? [.. bytes.Skip(3)] : bytes;
    }

    private static List<Found> Tokens(string file, byte[] bytes, List<Token> tokens, bool settings, SecretAllowances allowances, ScanTally tally)
    {
        var found = settings ? Names(file, bytes, tokens, allowances) : [];
        var texts = tokens.Where(token => token.Key is null).ToList();
        foreach (var format in SecretFormats.Values)
        {
            if (texts.Select(text => (Text: text, Match: First(text.Text, 0, text.Text.Length, format, file, text.Path, allowances, text.Decoded, tally))).FirstOrDefault(entry => entry.Match is not null) is { Text: { } text, Match: { } match })
            {
                found.Add(new Found(Located(file, bytes, text.Offset, match.Key, format.Kind)) { Encoded = match.Encoded, Evidence = format.Evidence, Hash = match.Hash });
            }
        }

        return found;
    }

    private static List<Found> Names(string file, byte[] bytes, List<Token> tokens, SecretAllowances allowances) =>
        [.. tokens.Where(token => token.Key is not null && Named(token) && !allowances.Allows(file, Evidence.Name, token.Path, token.Value ?? string.Empty))
            .Select(token => Located(file, bytes, token.Offset, token.Path, null))];

    private static bool Named(Token token)
    {
        var segments = token.Path!.Split(':');
        return (token.Value is { Length: > 0 } || token.Section)
            && segments.Where((segment, index) => SecretNames.Setting(segment, index == segments.Length - 1 ? token.Value : null, index == segments.Length - 1)).Any();
    }

    private static List<Found> Streamed(Stream stream, Encoding encoding, string file, SecretAllowances allowances, ScanTally tally)
    {
        var found = new List<(int Order, Found Found)>();
        var pending = SecretFormats.Values.Select((format, order) => (Format: format, Order: order)).ToList();
        using var reader = new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: true, bufferSize: Chunk);
        var buffer = new char[Chunk + Overlap + Context];
        var carried = 0;
        var from = 0;
        var phase = 0;
        var line = 1;
        var column = 1;
        while (true)
        {
            var read = reader.ReadBlock(buffer, carried, Chunk);
            var length = carried + read;
            var final = read < Chunk;
            var text = new string(buffer, 0, length);
            var limit = final ? length : length - Overlap;
            var start = phase;
            var decoded = new Lazy<List<(int Index, string Text)>>(() => Base64Runs.Decoded(text, limit, start));
            foreach (var (format, order) in pending.ToList())
            {
                if (First(text, from, limit, format, file, null, allowances, decoded, tally) is { } match)
                {
                    var (at, place) = Advance(text, match.Index, line, column);
                    found.Add((order, new Found(file, at, place, match.Key, format.Kind) { Encoded = match.Encoded, Evidence = format.Evidence, Hash = match.Hash }));
                    pending.Remove((format, order));
                }
            }

            if (final || pending.Count == 0)
            {
                break;
            }

            var kept = Math.Max(0, limit - Context);
            (line, column) = Advance(text, kept, line, column);
            phase = Phase(text, kept, phase);
            carried = length - kept;
            from = limit - kept;
            Array.Copy(buffer, kept, buffer, 0, carried);
        }

        return [.. found.OrderBy(entry => entry.Order).Select(entry => entry.Found)];
    }

    private static int Phase(string text, int next, int phase)
    {
        var start = next;
        while (start > 0 && Base64Runs.IsDigit(text[start - 1]))
        {
            start--;
        }

        return start == 0 ? (phase + next) % 4 : (next - start) % 4;
    }

    private static Candidate? First(string text, int from, int limit, Format format, string file, string? key, SecretAllowances allowances, Lazy<List<(int Index, string Text)>> runs, ScanTally tally)
    {
        if (Matches(text, from, limit, format, file, key, allowances, tally) is { } found)
        {
            return found;
        }

        foreach (var (at, decoded) in runs.Value)
        {
            if (Matches(decoded, 0, decoded.Length, format, file, key, allowances, tally) is { } inside)
            {
                return new Candidate(at, inside.Key, inside.Hash) { Encoded = true };
            }
        }

        return null;
    }

    private static Candidate? Matches(string text, int from, int limit, Format format, string file, string? key, SecretAllowances allowances, ScanTally tally)
    {
        tally.Hand(text.Length - from);
        for (var match = format.Pattern.Match(text, from); match.Success && match.Index < limit; match = match.NextMatch())
        {
            if (format.Holds(text, match) is not { } lead)
            {
                continue;
            }

            var named = lead.Name ?? key;
            var value = Format.Value(match);
            if (!allowances.Allows(file, format.Evidence, named, value))
            {
                return new Candidate(lead.Index, named, format.Evidence is Evidence.Provider ? SecretAllowances.Hash(value) : null);
            }
        }

        return null;
    }

    private static (int Line, int Column) Advance(string text, int end, int line, int column)
    {
        for (var index = 0; index < end; index++)
        {
            (line, column) = text[index] == '\n' ? (line + 1, 1) : (line, column + 1);
        }

        return (line, column);
    }

    private static bool Scanned(string file, HashSet<string> assemblies)
    {
        var name = Path.GetFileName(file);
        return !name.EndsWith(".deps.json", StringComparison.OrdinalIgnoreCase)
            && !name.EndsWith(".runtimeconfig.json", StringComparison.OrdinalIgnoreCase)
            && !(name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && assemblies.Contains(Path.ChangeExtension(file, null)));
    }

    /// <summary>A JSON file's property names (with their configuration path and string value), string values and comments, decoded; null when it is not JSON.</summary>
    private static List<Token>? Json(byte[] bytes)
    {
        var tokens = new List<Token>();
        var path = new List<string?>();
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Allow, AllowTrailingCommas = true });
        string? property = null;
        Token? named = null;
        try
        {
            while (reader.Read())
            {
                var offset = (int)reader.TokenStartIndex;
                switch (reader.TokenType)
                {
                    case JsonTokenType.PropertyName:
                        property = reader.GetString()!;
                        var parent = string.Join(":", path.Where(segment => segment is not null));
                        named = new Token(property, parent.Length > 0 ? parent + ":" + property : property, property, offset);
                        tokens.Add(named);
                        break;
                    case JsonTokenType.StartObject or JsonTokenType.StartArray:
                        named?.Open();
                        path.Add(property);
                        (property, named) = (null, null);
                        break;
                    case JsonTokenType.EndObject or JsonTokenType.EndArray:
                        path.RemoveAt(path.Count - 1);
                        (property, named) = (null, null);
                        break;
                    case JsonTokenType.String:
                        var value = reader.GetString()!;
                        named?.Hold(value);
                        tokens.Add(new Token(null, Joined(path, property), value, offset));
                        (property, named) = (null, null);
                        break;
                    case JsonTokenType.Comment:
                        tokens.Add(new Token(null, null, reader.GetComment(), offset));
                        break;
                    default:
                        (property, named) = (null, null);
                        break;
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return tokens;
    }

    private static string? Joined(List<string?> path, string? property)
    {
        var segments = path.Append(property).Where(segment => segment is not null).ToList();
        return segments.Count > 0 ? string.Join(":", segments) : null;
    }

    private static Found Located(string file, byte[] bytes, int offset, string? key, string? kind)
    {
        var line = 1;
        var column = 1;
        for (var index = 0; index < offset && index < bytes.Length; index++)
        {
            (line, column) = bytes[index] == (byte)'\n' ? (line + 1, 1) : (line, column + 1);
        }

        return new Found(file, line, column, key, kind);
    }

    private static string Relative(string file, string publish)
    {
        var root = Path.GetFullPath(publish).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(file);
        return (full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length) : full).Replace('\\', '/');
    }

    /// <summary>A match not allowed: where it starts, the key or name holding it, and the hash of a provider's key.</summary>
    private sealed class Candidate(int index, string? key, string? hash)
    {
        public int Index { get; } = index;

        public string? Key { get; } = key;

        public string? Hash { get; } = hash;

        public bool Encoded { get; set; }
    }

    /// <summary>A key (with its path and the string it holds, or whether it opens a section) or a text read from a file, at a byte offset.</summary>
    private sealed class Token(string? key, string? path, string text, int offset)
    {
        public string? Key { get; } = key;

        public string? Path { get; } = path;

        public string Text { get; } = text;

        public int Offset { get; } = offset;

        public string? Value { get; private set; }

        public bool Section { get; private set; }

        public Lazy<List<(int Index, string Text)>> Decoded { get; } = new(() => Base64Runs.Decoded(text, text.Length, 0));

        public void Hold(string value) => Value = value;

        public void Open() => Section = true;
    }
}

/// <summary>
/// A secret found in a published file: the key that names it, or the kind of value it looks like (in base64 or not) and
/// the key holding it; or a file that could not be checked in time.
/// </summary>
internal sealed class Found(string file, int line, int column, string? key, string? kind)
{
    public Found(Found located)
        : this(located.File, located.Line, located.Column, located.Key, located.Kind)
    {
    }

    public string File { get; } = file;

    public int Line { get; } = line;

    public int Column { get; } = column;

    public string? Key { get; } = key;

    public string? Kind { get; } = kind;

    public bool Encoded { get; set; }

    public bool Unchecked { get; set; }

    public Evidence Evidence { get; set; }

    public string? Hash { get; set; }
}

/// <summary>The characters the scan hands its patterns, counted across the files of a publish.</summary>
internal sealed class ScanTally
{
    public long Handed { get; private set; }

    public void Hand(int characters) => Handed += characters;
}

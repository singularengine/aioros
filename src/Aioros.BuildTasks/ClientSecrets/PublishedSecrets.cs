using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// The secrets a client publish would ship: every published text file is read, a JSON file as JSON so that escapes are
/// decoded and keys are seen at every depth, and its values are matched against the formats of well-known credentials;
/// the client settings' keys are matched against the names of secrets, segment by segment of their configuration path.
/// </summary>
internal static class PublishedSecrets
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static readonly HashSet<string> Texts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".json", ".jsonc", ".xml", ".config", ".txt", ".pem", ".key", ".p8", ".crt", ".cer", ".yaml", ".yml", ".ini", ".env", ".properties", ".toml", ".conf", ".cfg", ".settings",
    };

    private static readonly Regex Named = new(
        "connection[-_]?string|conn[-_]?str|secret|passw(or)?d|passphrase|credential|token|(api|access|private|signing|encryption|master)[-_]?key|^pwd$|^key$|[-_.]key$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);

    private static readonly (string Kind, Regex Pattern)[] Values =
    [
        ("a connection string's password", new Regex("\\b(password|pwd)\\s*=", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout)),
        ("a private key", new Regex("-----BEGIN [A-Z ]*PRIVATE KEY( BLOCK)?-----", RegexOptions.CultureInvariant, Timeout)),
        ("a GitHub token", new Regex("\\b(gh[pousr]_[0-9A-Za-z]{30,}|github_pat_[0-9A-Za-z_]{20,})", RegexOptions.CultureInvariant, Timeout)),
        ("a Stripe key", new Regex("\\b([rs]k_(live|test)_[0-9A-Za-z]{10,}|whsec_[0-9A-Za-z]{20,})", RegexOptions.CultureInvariant, Timeout)),
        ("a Slack token", new Regex("\\bxox[abposr]-[0-9A-Za-z-]{10,}", RegexOptions.CultureInvariant, Timeout)),
        ("an AWS access key", new Regex("\\b(AKIA|ASIA)[0-9A-Z]{16}\\b", RegexOptions.CultureInvariant, Timeout)),
        ("a Google API key", new Regex("\\bAIza[0-9A-Za-z_-]{35}", RegexOptions.CultureInvariant, Timeout)),
        ("a JSON Web Token", new Regex("\\beyJ[0-9A-Za-z_-]{8,}\\.eyJ[0-9A-Za-z_-]{8,}\\.[0-9A-Za-z_-]{8,}", RegexOptions.CultureInvariant, Timeout)),
    ];

    /// <summary>What was found, in a stable order: the file relative to the publish folder, where, and the key or the kind of value.</summary>
    public static IReadOnlyList<Found> Find(string publish, string settings)
    {
        var files = Directory.GetFiles(publish, "*", SearchOption.AllDirectories);
        var assemblies = new HashSet<string>(files.Where(file => file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).Select(file => Path.ChangeExtension(file, null)), StringComparer.OrdinalIgnoreCase);
        return [.. files.Where(file => Scanned(file, assemblies)).OrderBy(file => file, StringComparer.Ordinal).SelectMany(file => Scan(file, Relative(file, publish), settings))];
    }

    private static IEnumerable<Found> Scan(string file, string relative, string settings)
    {
        var bytes = Read(file);
        var start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        var json = Path.GetExtension(file).StartsWith(".json", StringComparison.OrdinalIgnoreCase) ? Json(bytes, start) : null;
        var tokens = json ?? [new Token(null, null, Encoding.UTF8.GetString(bytes, start, bytes.Length - start), start)];
        var named = string.Equals(relative, settings, StringComparison.OrdinalIgnoreCase)
            ? tokens.Where(token => token.Key is not null && token.Key.Split(':').Any(segment => Named.IsMatch(segment))).Select(token => Located(relative, bytes, token.Offset, token.Path, null))
            : [];
        var texts = tokens.Where(token => token.Key is null).ToList();
        return named.Concat(Values
            .Select(value => texts.Select(text => (Text: text, Match: value.Pattern.Match(text.Text))).FirstOrDefault(found => found.Match.Success) is { Text: { } text } found
                ? Located(relative, bytes, json is null ? start + Encoding.UTF8.GetByteCount(text.Text.Substring(0, found.Match.Index)) : text.Offset, text.Path, value.Kind)
                : null)
            .Where(found => found is not null)
            .Select(found => found!));
    }

    private static byte[] Read(string file)
    {
        using var stream = File.OpenRead(file);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static bool Scanned(string file, HashSet<string> assemblies)
    {
        var name = Path.GetFileName(file);
        return Texts.Contains(Path.GetExtension(file))
            && !name.EndsWith(".deps.json", StringComparison.OrdinalIgnoreCase)
            && !name.EndsWith(".runtimeconfig.json", StringComparison.OrdinalIgnoreCase)
            && !(name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && assemblies.Contains(Path.ChangeExtension(file, null)));
    }

    /// <summary>A JSON file's property names (with their configuration path), string values and comments, decoded; null when it is not JSON.</summary>
    private static List<Token>? Json(byte[] bytes, int start)
    {
        var tokens = new List<Token>();
        var path = new List<string?>();
        var reader = new Utf8JsonReader(new ReadOnlySpan<byte>(bytes, start, bytes.Length - start), new JsonReaderOptions { CommentHandling = JsonCommentHandling.Allow, AllowTrailingCommas = true });
        string? property = null;
        try
        {
            while (reader.Read())
            {
                var offset = start + (int)reader.TokenStartIndex;
                switch (reader.TokenType)
                {
                    case JsonTokenType.PropertyName:
                        property = reader.GetString()!;
                        var parent = string.Join(":", path.Where(segment => segment is not null));
                        tokens.Add(new Token(property, parent.Length > 0 ? parent + ":" + property : property, property, offset));
                        break;
                    case JsonTokenType.StartObject or JsonTokenType.StartArray:
                        path.Add(property);
                        property = null;
                        break;
                    case JsonTokenType.EndObject or JsonTokenType.EndArray:
                        path.RemoveAt(path.Count - 1);
                        property = null;
                        break;
                    case JsonTokenType.String:
                        tokens.Add(new Token(null, Joined(path, property), reader.GetString()!, offset));
                        property = null;
                        break;
                    case JsonTokenType.Comment:
                        tokens.Add(new Token(null, null, reader.GetComment(), offset));
                        break;
                    default:
                        property = null;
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

    /// <summary>A key (with its path) or a text read from a file, at a byte offset.</summary>
    private sealed class Token(string? key, string? path, string text, int offset)
    {
        public string? Key { get; } = key;

        public string? Path { get; } = path;

        public string Text { get; } = text;

        public int Offset { get; } = offset;
    }
}

/// <summary>A secret found in a published file: the key that names it, or the kind of value it looks like and the key holding it.</summary>
internal sealed class Found(string file, int line, int column, string? key, string? kind)
{
    public string File { get; } = file;

    public int Line { get; } = line;

    public int Column { get; } = column;

    public string? Key { get; } = key;

    public string? Kind { get; } = kind;
}

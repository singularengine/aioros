using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// The names that hold a secret, read word by word (split at <c>-</c>, <c>_</c>, <c>.</c>, spaces and capitals), as
/// gitleaks' generic rules look for a secret-like name assigned a value: a client setting's key, judged by its value
/// when the name alone is ambiguous (a <c>Key</c> holding a plain setting, not a credential), and the name of a
/// <c>NAME=value</c> or <c>name: value</c> line, whose value must not be a placeholder.
/// </summary>
internal static class SecretNames
{
    private static readonly HashSet<string> Whole = new(StringComparer.Ordinal) { "token", "pwd", "pw", "pass", "credential", "credentials" };

    private static readonly string[] Endings =
    [
        "connectionstring", "connectionstrings", "connstr", "secret", "secrets", "password", "passwd", "passphrase",
        "apikey", "accesskey", "secretkey", "privatekey", "signingkey", "encryptionkey", "masterkey",
        "accesstoken", "refreshtoken", "bearertoken", "authtoken", "apitoken",
    ];

    private static readonly HashSet<string> Passwords = new(StringComparer.Ordinal) { "pass", "pw", "pwd", "passwd", "password" };

    private static readonly HashSet<string> Assigned = new(StringComparer.Ordinal) { "password", "passwd", "pwd", "pw", "pass", "secret", "token" };

    private static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase)
    {
        "null", "nil", "none", "true", "false", "empty", "required", "optional", "example", "sample", "placeholder",
        "redacted", "undefined", "string", "secret", "password", "token", "value", "todo", "tbd",
    };

    private static readonly Regex Chord = new("^(?:(?:ctrl|control|alt|shift|meta|cmd|command|win|super|option)\\+)+[a-z0-9]{1,12}$", SecretFormats.Linear | RegexOptions.IgnoreCase, SecretFormats.Timeout);

    private static readonly Regex Plain = new("^[A-Za-z]+(?:[-_. ][A-Za-z]+)*(?:[-_.][vV]?[0-9]{1,3})?$", SecretFormats.Linear, SecretFormats.Timeout);

    /// <summary>Whether a client setting's configuration path segment names a secret, given the string it holds when it is the last one.</summary>
    public static bool Setting(string segment, string? value, bool last)
    {
        var words = Words(segment);
        if (words.Count == 0)
        {
            return false;
        }

        var name = string.Concat(words);
        return Whole.Contains(name)
            || Endings.Any(ending => name.EndsWith(ending, StringComparison.Ordinal))
            || Passwords.Contains(words[words.Count - 1])
            || (last && words[words.Count - 1] == "key" && name != "publickey" && value is not null && !Setting(value));
    }

    /// <summary>
    /// Whether the name of a <c>NAME=value</c> or <c>name: value</c> line names a secret: by its last word or its ending,
    /// or by a last word <c>key</c> (not <c>PublicKey</c>) holding a value as random as a key, sixteen characters or more
    /// and not a plain setting, as gitleaks asks a generic key for entropy.
    /// </summary>
    public static bool Line(string name, string value)
    {
        var words = Words(name);
        if (words.Count == 0)
        {
            return false;
        }

        var joined = string.Concat(words);
        return Assigned.Contains(words[words.Count - 1])
            || Endings.Any(ending => joined.EndsWith(ending, StringComparison.Ordinal))
            || (words[words.Count - 1] == "key" && joined != "publickey" && value.Length >= 16 && !Setting(value) && Entropy(value) >= 3.5);
    }

    /// <summary>
    /// Whether a value stands for a secret rather than holding one: an environment or template reference, a bracketed
    /// hint, one character repeated, a word such as <c>required</c>, or, where <paramref name="labels"/> allows, a single
    /// word capitalized as a label.
    /// </summary>
    public static bool Placeholder(string value, bool labels = true) =>
        value.StartsWith("${", StringComparison.Ordinal)
        || value.StartsWith("$(", StringComparison.Ordinal)
        || value.StartsWith("{{", StringComparison.Ordinal)
        || (value.StartsWith("<", StringComparison.Ordinal) && value.EndsWith(">", StringComparison.Ordinal))
        || (value.Length > 1 && value.StartsWith("%", StringComparison.Ordinal) && value.EndsWith("%", StringComparison.Ordinal))
        || (value[0] == '$' && value.Skip(1).All(character => character is '_' || char.IsLetterOrDigit(character)))
        || (value.Length >= 3 && value.All(character => character == value[0]))
        || Stopwords.Contains(value)
        || (labels && char.IsUpper(value[0]) && value.Skip(1).All(char.IsLower));

    /// <summary>
    /// Whether a value is a plain setting rather than a key: three characters or fewer, a key chord, or a name of letters
    /// and separators (optionally ending in a version) that is not as random as a key.
    /// </summary>
    private static bool Setting(string value) =>
        value.Length <= 3
        || Chord.IsMatch(value)
        || (Plain.IsMatch(value) && !(value.Length >= 16 && Entropy(value) >= 4.2));

    private static double Entropy(string value) => value.GroupBy(character => character).Sum(group =>
    {
        var share = (double)group.Count() / value.Length;
        return -share * Math.Log(share, 2);
    });

    private static List<string> Words(string name)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        for (var index = 0; index < name.Length; index++)
        {
            var character = name[index];
            if (!char.IsLetterOrDigit(character))
            {
                Flush(words, word);
                continue;
            }

            if (word.Length > 0 && Starts(name, index))
            {
                Flush(words, word);
            }

            word.Append(char.ToLowerInvariant(character));
        }

        Flush(words, word);
        return words;
    }

    private static bool Starts(string name, int index)
    {
        var previous = name[index - 1];
        var character = name[index];
        return (char.IsUpper(character) && char.IsLower(previous))
            || (char.IsUpper(character) && char.IsUpper(previous) && index + 1 < name.Length && char.IsLower(name[index + 1]))
            || (char.IsDigit(character) != char.IsDigit(previous));
    }

    private static void Flush(List<string> words, StringBuilder word)
    {
        if (word.Length > 0)
        {
            words.Add(word.ToString());
            word.Clear();
        }
    }
}

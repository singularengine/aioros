using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// Decides whether a file is text and how to decode it: a byte order mark says so, as does UTF-16's pattern of NUL bytes;
/// a file whose name says it is text (a configuration, a key, a document or a script) is read as text whatever its bytes,
/// so a stray NUL cannot hide it; any other file is a binary when its first block starts with the signature of an
/// assembly, an archive, an image, a font or media, or holds NUL bytes in more than 1% of it, a share instead of Git's
/// and GNU grep's single NUL, since the scan decides what ships rather than how to show a diff.
/// </summary>
internal static class TextFiles
{
    public const int Block = 8192;

    private static readonly byte[][] Binaries =
    [
        [0x4D, 0x5A],
        [0x7F, 0x45, 0x4C, 0x46],
        [0xCA, 0xFE, 0xBA, 0xBE],
        [0xCF, 0xFA, 0xED, 0xFE],
        [0xCE, 0xFA, 0xED, 0xFE],
        [0x50, 0x4B, 0x03, 0x04],
        [0x50, 0x4B, 0x05, 0x06],
        [0x1F, 0x8B],
        [0x28, 0xB5, 0x2F, 0xFD],
        [0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C],
        [0x52, 0x61, 0x72, 0x21],
        [0x42, 0x5A, 0x68],
        [0xFD, 0x37, 0x7A, 0x58, 0x5A],
        [0x89, 0x50, 0x4E, 0x47],
        [0xFF, 0xD8, 0xFF],
        [0x47, 0x49, 0x46, 0x38],
        [0x52, 0x49, 0x46, 0x46],
        [0x25, 0x50, 0x44, 0x46],
        [0x77, 0x4F, 0x46, 0x46],
        [0x77, 0x4F, 0x46, 0x32],
        [0x4F, 0x54, 0x54, 0x4F],
        [0x4F, 0x67, 0x67, 0x53],
        [0x49, 0x44, 0x33],
        [0x66, 0x4C, 0x61, 0x43],
        [0x1A, 0x45, 0xDF, 0xA3],
    ];

    private static readonly HashSet<string> Texts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".text", ".json", ".jsonc", ".json5", ".env", ".pem", ".key", ".p8", ".crt", ".cer", ".csr", ".pub",
        ".yaml", ".yml", ".ini", ".properties", ".toml", ".conf", ".cfg", ".config", ".settings", ".xml", ".plist",
        ".md", ".markdown", ".csv", ".tsv", ".log", ".js", ".mjs", ".cjs", ".ts", ".map", ".html", ".htm", ".css",
        ".svg", ".sh", ".bash", ".ps1", ".psm1", ".bat", ".cmd", ".py", ".rb", ".sql", ".axaml", ".xaml", ".razor",
        ".cshtml", ".cs", ".resx", ".bak", ".old", ".orig", ".tmp",
    };

    /// <summary>The encoding of the text file <paramref name="name"/> whose first bytes are <paramref name="head"/>, or null for a binary.</summary>
    public static Encoding? Encoding(string name, byte[] head, int count)
    {
        if (Marked(head, count) is { } marked)
        {
            return marked;
        }

        var (even, odd) = Nuls(head, count);
        var named = Named(name);
        var binary = !named && Binaries.Any(signature => Starts(head, count, signature));
        if (binary)
        {
            return null;
        }

        var pairs = count / 2;
        return pairs > 0 && odd * 10 >= pairs * 3 && even * 20 <= pairs ? new UnicodeEncoding(bigEndian: false, byteOrderMark: false)
            : pairs > 0 && even * 10 >= pairs * 3 && odd * 20 <= pairs ? new UnicodeEncoding(bigEndian: true, byteOrderMark: false)
            : named || (even + odd) * 100 <= count ? new UTF8Encoding(false)
            : null;
    }

    private static bool Named(string name)
    {
        var file = Path.GetFileName(name);
        return Texts.Contains(Path.GetExtension(file)) || file.StartsWith(".env", StringComparison.OrdinalIgnoreCase);
    }

    private static (int Even, int Odd) Nuls(byte[] head, int count)
    {
        var even = 0;
        var odd = 0;
        for (var index = 0; index < count; index++)
        {
            if (head[index] == 0 && index % 2 == 0)
            {
                even++;
            }
            else if (head[index] == 0)
            {
                odd++;
            }
        }

        return (even, odd);
    }

    private static Encoding? Marked(byte[] head, int count)
    {
        if (Starts(head, count, 0xEF, 0xBB, 0xBF))
        {
            return new UTF8Encoding(false);
        }

        if (Starts(head, count, 0xFF, 0xFE, 0x00, 0x00))
        {
            return new UTF32Encoding(bigEndian: false, byteOrderMark: true);
        }

        if (Starts(head, count, 0x00, 0x00, 0xFE, 0xFF))
        {
            return new UTF32Encoding(bigEndian: true, byteOrderMark: true);
        }

        if (Starts(head, count, 0xFF, 0xFE))
        {
            return new UnicodeEncoding(bigEndian: false, byteOrderMark: true);
        }

        if (Starts(head, count, 0xFE, 0xFF))
        {
            return new UnicodeEncoding(bigEndian: true, byteOrderMark: true);
        }

        return null;
    }

    private static bool Starts(byte[] head, int count, params byte[] signature)
    {
        if (count < signature.Length)
        {
            return false;
        }

        for (var index = 0; index < signature.Length; index++)
        {
            if (head[index] != signature[index])
            {
                return false;
            }
        }

        return true;
    }
}

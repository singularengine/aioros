using System.Buffers.Binary;
using System.Collections.Immutable;
using System.IO.Hashing;
using System.Reflection;
using System.Runtime.InteropServices;
using Aioros.Avalonia.Html.Vectors;
using Avalonia;
using Avalonia.Media.Imaging;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The image files of the loaded assemblies' Avalonia resources (<c>AvaloniaResource</c> items: <c>/Assets/earth.jpg</c> in
/// XAML, <c>AssetLoader.Open</c> in an app's converter), so a bitmap decoded from one is written as the address the web
/// host serves the file at, <c>/_aioros/images/{fingerprint}/{assembly}/{path}</c>, rather than encoded into every page. A
/// decoded bitmap keeps nothing of where it came from, so it is matched to its file by its pixels: the files whose header
/// gives the bitmap's pixel size are decoded once each and kept by the hash of their pixels, and the fingerprint is the
/// hash of the file's bytes. A bitmap no file decodes to (drawn, scaled or made in memory) has no stable address and is
/// written as a PNG data URI.
/// </summary>
internal static class ServedImages
{
    /// <summary>Where the web host serves an image of an assembly's resources: <c>{Path}/{fingerprint}/{assembly}/{path}</c>.</summary>
    public const string Path = "/_aioros/images";

    private static ImmutableDictionary<string, ImmutableArray<Candidate>> _assemblies = ImmutableDictionary<string, ImmutableArray<Candidate>>.Empty.WithComparers(StringComparer.Ordinal);

    private static ImmutableHashSet<Candidate> _decoded = [];

    private static ImmutableDictionary<PixelKey, string> _addresses = ImmutableDictionary<PixelKey, string>.Empty;

    /// <summary>
    /// The source an <c>&lt;img&gt;</c>, a CSS <c>url()</c> or an SVG <c>&lt;image&gt;</c> shows the bitmap from, in the
    /// variant given: its file's address with the variant's query, or the variant as a PNG data URI.
    /// </summary>
    public static string Source(Bitmap bitmap, ImageVariant? variant = null)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        variant ??= ImageVariant.None;
        if (Pixels(bitmap) is { } key && Find(key) is { } address)
        {
            return address + variant.Query;
        }

        if (variant.IsNone)
        {
            return "data:image/png;base64," + Drawings.Encode(bitmap).Base64;
        }

        using var applied = variant.Apply(bitmap);
        return "data:image/png;base64," + Drawings.Encode(applied).Base64;
    }

    public static string? ContentType(string path) => System.IO.Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".bmp" => "image/bmp",
        _ => null,
    };

    /// <summary>The address of an image file of an assembly's resources, by the fingerprint of its bytes.</summary>
    public static string Address(string assembly, string path, ReadOnlySpan<byte> bytes) =>
        $"{Path}/{AvaloniaResourceFiles.Fingerprint(bytes)}/{Uri.EscapeDataString(assembly)}/{string.Join('/', path.Split('/').Select(Uri.EscapeDataString))}";

    private static string? Find(PixelKey key)
    {
        if (Volatile.Read(ref _addresses).TryGetValue(key, out var known))
        {
            return known;
        }

        foreach (var candidate in Candidates().Where(candidate => candidate.Width == key.Width && candidate.Height == key.Height && !Volatile.Read(ref _decoded).Contains(candidate)))
        {
            if (AvaloniaResourceFiles.Read(candidate.Assembly, candidate.File) is { } bytes && Decoded(bytes) is { } decoded)
            {
                ImmutableInterlocked.TryAdd(ref _addresses, decoded, Address(candidate.Assembly.GetName().Name!, candidate.File, bytes));
            }

            ImmutableInterlocked.Update(ref _decoded, static (decoded, done) => decoded.Add(done), candidate);
            if (Volatile.Read(ref _addresses).TryGetValue(key, out var found))
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The image files of every loaded assembly that has Avalonia resources, each with the pixel size its header gives, read once per assembly.</summary>
    private static IEnumerable<Candidate> Candidates() =>
        AppDomain.CurrentDomain.GetAssemblies().Where(static assembly => !assembly.IsDynamic && assembly.GetName().Name is not null)
            .SelectMany(static assembly => ImmutableInterlocked.GetOrAdd(ref _assemblies, assembly.FullName ?? assembly.GetName().Name!, static (_, owner) => Scan(owner), assembly));

    private static ImmutableArray<Candidate> Scan(Assembly assembly) =>
        [.. AvaloniaResourceFiles.Paths(assembly).Where(static path => ContentType(path) is not null)
            .Select(path => (path, size: AvaloniaResourceFiles.Read(assembly, path) is { } bytes ? Size(bytes) : null))
            .Where(static file => file.size is not null)
            .Select(file => new Candidate(assembly, file.path, file.size!.Value.Width, file.size.Value.Height))];

    /// <summary>The pixel size an image file's header gives: PNG, GIF, BMP, JPEG and WebP; null for anything else.</summary>
    internal static (int Width, int Height)? Size(ReadOnlySpan<byte> file)
    {
        if (file.Length >= 24 && file.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G']))
        {
            return (BinaryPrimitives.ReadInt32BigEndian(file[16..]), BinaryPrimitives.ReadInt32BigEndian(file[20..]));
        }

        if (file.Length >= 10 && file.StartsWith("GIF8"u8))
        {
            return (BinaryPrimitives.ReadUInt16LittleEndian(file[6..]), BinaryPrimitives.ReadUInt16LittleEndian(file[8..]));
        }

        if (file.Length >= 26 && file.StartsWith("BM"u8))
        {
            return (BinaryPrimitives.ReadInt32LittleEndian(file[18..]), Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(file[22..])));
        }

        if (file.Length >= 30 && file.StartsWith("RIFF"u8) && file[8..].StartsWith("WEBP"u8))
        {
            return WebP(file);
        }

        return file.Length >= 4 && file[0] == 0xFF && file[1] == 0xD8 ? Jpeg(file) : null;
    }

    private static (int Width, int Height)? WebP(ReadOnlySpan<byte> file)
    {
        var chunk = file.Slice(12, 4);
        if (chunk.SequenceEqual("VP8 "u8))
        {
            return (BinaryPrimitives.ReadUInt16LittleEndian(file[26..]) & 0x3FFF, BinaryPrimitives.ReadUInt16LittleEndian(file[28..]) & 0x3FFF);
        }

        if (chunk.SequenceEqual("VP8L"u8))
        {
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(file[21..]);
            return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        return chunk.SequenceEqual("VP8X"u8)
            ? ((file[24] | (file[25] << 8) | (file[26] << 16)) + 1, (file[27] | (file[28] << 8) | (file[29] << 16)) + 1)
            : null;
    }

    private static (int Width, int Height)? Jpeg(ReadOnlySpan<byte> file)
    {
        var index = 2;
        while (index + 9 < file.Length && file[index] == 0xFF)
        {
            var marker = file[index + 1];
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                return (BinaryPrimitives.ReadUInt16BigEndian(file[(index + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(file[(index + 5)..]));
            }

            index += marker is 0xD8 or 0x01 or (>= 0xD0 and <= 0xD7) ? 2 : 2 + BinaryPrimitives.ReadUInt16BigEndian(file[(index + 2)..]);
        }

        return null;
    }

    private static PixelKey? Decoded(byte[] bytes)
    {
        try
        {
            using var bitmap = new Bitmap(new MemoryStream(bytes, writable: false));
            return Pixels(bitmap);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static PixelKey? Pixels(Bitmap bitmap)
    {
        var size = bitmap.PixelSize;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return null;
        }

        var stride = size.Width * 4;
        var pixels = new byte[stride * size.Height];
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(size), handle.AddrOfPinnedObject(), pixels.Length, stride);
        }
        catch (Exception error) when (error is NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
        finally
        {
            handle.Free();
        }

        return new PixelKey(size.Width, size.Height, bitmap.Format?.ToString(), XxHash128.HashToUInt128(pixels));
    }

    private sealed record Candidate(Assembly Assembly, string File, int Width, int Height);

    private readonly record struct PixelKey(int Width, int Height, string? Format, UInt128 Hash);
}

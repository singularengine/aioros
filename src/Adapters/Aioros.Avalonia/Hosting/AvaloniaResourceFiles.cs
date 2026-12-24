using System.Collections.Immutable;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The files an assembly embeds as Avalonia resources (<c>AvaloniaResource</c> items, read on the desktop through
/// <c>avares://</c> URIs), read from the assembly's <c>!AvaloniaResources</c> stream with no Avalonia type, so the web
/// host serves a library's fonts without starting Avalonia. The stream is Avalonia's
/// <c>AvaloniaResourcesIndexReaderWriter</c> layout: the index's size, the index (version 2, the entry count, and each
/// entry's path, offset and size) and then the files, each at its offset from the end of the index.
/// </summary>
public static class AvaloniaResourceFiles
{
    private const string Stream = "!AvaloniaResources";

    private const int Version = 2;

    private static ImmutableDictionary<string, ImmutableDictionary<string, (int Offset, int Size)>> _indexes =
        ImmutableDictionary<string, ImmutableDictionary<string, (int Offset, int Size)>>.Empty.WithComparers(StringComparer.Ordinal);

    /// <summary>The paths of the assembly's Avalonia resources, from the assembly's root (<c>Assets/Inter-Regular.ttf</c>).</summary>
    public static IEnumerable<string> Paths(Assembly assembly) => Index(assembly).Keys;

    /// <summary>The bytes of one resource, or null when the assembly has no resource at that path.</summary>
    public static async ValueTask<byte[]?> ReadAsync(Assembly assembly, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        if (!Index(assembly).TryGetValue(Key(path), out var entry) || assembly.GetManifestResourceStream(Stream) is not { } stream)
        {
            return null;
        }

        await using (stream)
        {
            var size = new byte[sizeof(int)];
            await stream.ReadExactlyAsync(size, cancellationToken);
            stream.Position = sizeof(int) + BitConverter.ToInt32(size) + entry.Offset;
            var bytes = new byte[entry.Size];
            await stream.ReadExactlyAsync(bytes, cancellationToken);
            return bytes;
        }
    }

    /// <summary>The bytes of one resource read at once, as the engine reads an image a page shows; null when the assembly has no resource at that path.</summary>
    public static byte[]? Read(Assembly assembly, string path)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        if (!Index(assembly).TryGetValue(Key(path), out var entry) || assembly.GetManifestResourceStream(Stream) is not { } stream)
        {
            return null;
        }

        using (stream)
        {
            var size = new byte[sizeof(int)];
            stream.ReadExactly(size);
            stream.Position = sizeof(int) + BitConverter.ToInt32(size) + entry.Offset;
            var bytes = new byte[entry.Size];
            stream.ReadExactly(bytes);
            return bytes;
        }
    }

    /// <summary>
    /// A font file (<c>.ttf</c> or <c>.otf</c>) of the Avalonia resources of the app's assembly with that name, as the web
    /// host serves the <c>@font-face</c> sources a page declares; null for any other file, or an assembly that is neither
    /// loaded nor among the app's own files.
    /// </summary>
    public static async ValueTask<byte[]?> ReadFontAsync(string assembly, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!(path.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".otf", StringComparison.OrdinalIgnoreCase)) || Find(assembly) is not { } owner)
        {
            return null;
        }

        return await ReadAsync(owner, path, cancellationToken);
    }

    /// <summary>
    /// An image file (<c>.png</c>, <c>.jpg</c>, <c>.gif</c>, <c>.webp</c>, <c>.bmp</c>) of the Avalonia resources of
    /// the app's assembly with that name, with its content type, as the web host serves the images a page shows by their
    /// address; null for any other file, an assembly that is neither loaded nor among the app's own files, or a fingerprint
    /// that is not the file's (<see cref="Fingerprint"/>), so an address names one content for good.
    /// </summary>
    public static async ValueTask<(byte[] Bytes, string ContentType)?> ReadImageAsync(string fingerprint, string assembly, string path, CancellationToken cancellationToken) =>
        await ReadImageAsync(fingerprint, assembly, path, null, cancellationToken);

    /// <summary>
    /// The variant of an image file its address query names (<see cref="ImageVariant"/>: <c>o</c> its opacity, <c>f</c> its
    /// flip, <c>t</c>, <c>s</c> and <c>a</c> its tile), as a PNG, or the file itself without one; nothing for a query that is
    /// not one variant's canonical form.
    /// </summary>
    public static async ValueTask<(byte[] Bytes, string ContentType)?> ReadImageAsync(string fingerprint, string assembly, string path, string? query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (ServedImages.ContentType(path) is not { } type || ImageVariant.Parse(query) is not { } variant || Find(assembly) is not { } owner || await ReadAsync(owner, path, cancellationToken) is not { } bytes
            || !string.Equals(Fingerprint(bytes), fingerprint, StringComparison.Ordinal))
        {
            return null;
        }

        return variant.IsNone ? (bytes, type) : (variant.Apply(bytes), "image/png");
    }

    /// <summary>The fingerprint of a file's bytes in its address: the first eight bytes of their SHA-256, in hexadecimal.</summary>
    public static string Fingerprint(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes).AsSpan(0, 8));

    private static string Key(string path) => path.TrimStart(Path.AltDirectorySeparatorChar);

    private static Assembly? Find(string name)
    {
        if (AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => string.Equals(assembly.GetName().Name, name, StringComparison.Ordinal)) is { } loaded)
        {
            return loaded;
        }

        return name.AsSpan().IndexOfAny("/\\:") < 0 && File.Exists(Path.Combine(AppContext.BaseDirectory, name + ".dll")) ? Assembly.Load(new AssemblyName(name)) : null;
    }

    private static ImmutableDictionary<string, (int Offset, int Size)> Index(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return ImmutableInterlocked.GetOrAdd(ref _indexes, assembly.FullName ?? assembly.GetName().Name ?? string.Empty, _ => ReadIndex(assembly));
    }

    private static ImmutableDictionary<string, (int Offset, int Size)> ReadIndex(Assembly assembly)
    {
        var entries = ImmutableDictionary.CreateBuilder<string, (int Offset, int Size)>(StringComparer.Ordinal);
        if (assembly.GetManifestResourceStream(Stream) is not { } stream)
        {
            return entries.ToImmutable();
        }

        using (stream)
        using (var reader = new BinaryReader(stream, Encoding.UTF8))
        {
            reader.ReadInt32();
            if (reader.ReadInt32() != Version)
            {
                return entries.ToImmutable();
            }

            var count = reader.ReadInt32();
            for (var index = 0; index < count; index++)
            {
                var path = reader.ReadString();
                var offset = reader.ReadInt32();
                var size = reader.ReadInt32();
                entries[Key(path)] = (offset, size);
            }
        }

        return entries.ToImmutable();
    }
}

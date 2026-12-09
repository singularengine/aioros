namespace Aioros.Runtime.Design;

/// <summary>What writing a frame to a <see cref="FrameRingWriter"/> did.</summary>
public enum FrameWrite
{
    Written,
    Unchanged,
    TooLarge,
}

/// <summary>What reading the latest frame from a <see cref="FrameRingReader"/> found.</summary>
public enum FrameRead
{
    Read,
    NoFrame,
    Torn,
    TooSmall,
}

/// <summary>A frame's sequence number and size, as its ring holds them.</summary>
public readonly record struct FrameInfo(long Sequence, int Width, int Height, int Stride)
{
    public int Length => Height * Stride;
}

/// <summary>
/// The layout of a frame ring file: a header, then two buffers written alternately, each with its own header. A buffer's
/// sequence is odd while it is written and twice its frame's number once written, as the Linux kernel's seqcount does,
/// so a reader that sees it odd, or changed after its copy, knows its copy is torn.
/// </summary>
public static class FrameRingLayout
{
    public const long Magic = 0x3130_4D52_4654_4941;

    public const int MagicOffset = 0;

    public const int CapacityOffset = 8;

    public const int LatestOffset = 16;

    public const int HeaderSize = 64;

    public const int BufferHeaderSize = 32;

    public const int BufferSequenceOffset = 0;

    public const int BufferWidthOffset = 8;

    public const int BufferHeightOffset = 12;

    public const int BufferStrideOffset = 16;

    public static long BufferOffset(int capacity, long frame) => HeaderSize + (frame & 1) * ((long)BufferHeaderSize + capacity);

    public static long FileSize(int capacity) => HeaderSize + 2L * (BufferHeaderSize + capacity);
}

/// <summary>Writes a view's frames to a file-backed map, for one reader in another process.</summary>
public sealed class FrameRingWriter : IDisposable
{
    private FrameRingWriter(string path, int capacity)
    {
        Path = path;
        Capacity = capacity;
    }

    public string Path { get; }

    public int Capacity { get; }

    public long Sequence => 0;

    public static FrameRingWriter Create(string path, int capacity) => new(path, capacity);

    public FrameWrite Write(ReadOnlySpan<byte> pixels, int width, int height, int stride) => FrameWrite.TooLarge;

    public void Dispose()
    {
    }
}

/// <summary>Reads the latest frame of a ring another process writes.</summary>
public sealed class FrameRingReader : IDisposable
{
    private FrameRingReader(string path) => Path = path;

    public string Path { get; }

    public long Sequence => 0;

    public static FrameRingReader Open(string path) => new(path);

    public FrameRead Read(Span<byte> destination, out FrameInfo frame)
    {
        frame = default;
        return FrameRead.NoFrame;
    }

    public void Dispose()
    {
    }
}

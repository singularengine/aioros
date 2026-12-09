using System.IO.MemoryMappedFiles;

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

/// <summary>
/// Writes a view's frames to a file-backed map, for a reader in another process: each frame goes to the buffer the last
/// one did not use, between an odd and an even sequence, and only then becomes the latest. A frame equal to the last is
/// not written. Writing allocates nothing.
/// </summary>
public sealed class FrameRingWriter : IDisposable
{
    private readonly MemoryMappedFile _map;

    private readonly MemoryMappedViewAccessor _view;

    private readonly byte[] _last;

    private FrameInfo _written;

    private FrameRingWriter(string path, int capacity)
    {
        Path = path;
        Capacity = capacity;
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.ReadWrite, Share = FileShare.ReadWrite };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using (var file = new FileStream(path, options))
        {
            file.SetLength(FrameRingLayout.FileSize(capacity));
        }

        _map = MemoryMappedFile.CreateFromFile(path, FileMode.Open, null, 0, MemoryMappedFileAccess.ReadWrite);
        _view = _map.CreateViewAccessor();
        _view.Write(FrameRingLayout.CapacityOffset, capacity);
        _view.Write(FrameRingLayout.LatestOffset, 0L);
        Interlocked.MemoryBarrier();
        _view.Write(FrameRingLayout.MagicOffset, FrameRingLayout.Magic);
        _last = new byte[capacity];
    }

    public string Path { get; }

    public int Capacity { get; }

    /// <summary>The number of the last frame written; 0 before the first.</summary>
    public long Sequence => _written.Sequence;

    public static FrameRingWriter Create(string path, int capacity)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        return new FrameRingWriter(path, capacity);
    }

    public FrameWrite Write(ReadOnlySpan<byte> pixels, int width, int height, int stride)
    {
        var length = (long)height * stride;
        if (length > Capacity || pixels.Length < length)
        {
            return FrameWrite.TooLarge;
        }

        var frame = pixels[..(int)length];
        if (_written.Sequence > 0 && _written.Width == width && _written.Height == height && _written.Stride == stride && frame.SequenceEqual(_last.AsSpan(0, (int)length)))
        {
            return FrameWrite.Unchanged;
        }

        var next = _written.Sequence + 1;
        var buffer = FrameRingLayout.BufferOffset(Capacity, next);
        _view.Write(buffer + FrameRingLayout.BufferSequenceOffset, (2 * next) - 1);
        Interlocked.MemoryBarrier();
        _view.Write(buffer + FrameRingLayout.BufferWidthOffset, width);
        _view.Write(buffer + FrameRingLayout.BufferHeightOffset, height);
        _view.Write(buffer + FrameRingLayout.BufferStrideOffset, stride);
        _view.SafeMemoryMappedViewHandle.WriteSpan((ulong)(_view.PointerOffset + buffer + FrameRingLayout.BufferHeaderSize), frame);
        Interlocked.MemoryBarrier();
        _view.Write(buffer + FrameRingLayout.BufferSequenceOffset, 2 * next);
        Interlocked.MemoryBarrier();
        _view.Write(FrameRingLayout.LatestOffset, next);
        frame.CopyTo(_last);
        _written = new FrameInfo(next, width, height, stride);
        return FrameWrite.Written;
    }

    public void Dispose()
    {
        _view.Dispose();
        _map.Dispose();
    }
}

/// <summary>
/// Reads the latest frame of a ring another process writes, and tells a torn copy from a whole one by the buffer's
/// sequence before and after the copy. Reading allocates nothing.
/// </summary>
public sealed class FrameRingReader : IDisposable
{
    private readonly MemoryMappedFile _map;

    private readonly MemoryMappedViewAccessor _view;

    private readonly int _capacity;

    private FrameRingReader(string path)
    {
        Path = path;
        _map = MemoryMappedFile.CreateFromFile(new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete), null, 0, MemoryMappedFileAccess.ReadWrite, HandleInheritability.None, leaveOpen: false);
        _view = _map.CreateViewAccessor();
        _capacity = _view.ReadInt64(FrameRingLayout.MagicOffset) == FrameRingLayout.Magic ? _view.ReadInt32(FrameRingLayout.CapacityOffset) : 0;
    }

    public string Path { get; }

    /// <summary>The number of the latest frame written; 0 before the first.</summary>
    public long Sequence => _view.ReadInt64(FrameRingLayout.LatestOffset);

    public static FrameRingReader Open(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return new FrameRingReader(path);
    }

    public FrameRead Read(Span<byte> destination, out FrameInfo frame)
    {
        frame = default;
        var latest = Sequence;
        if (latest == 0 || _capacity == 0)
        {
            return FrameRead.NoFrame;
        }

        var buffer = FrameRingLayout.BufferOffset(_capacity, latest);
        var before = _view.ReadInt64(buffer + FrameRingLayout.BufferSequenceOffset);
        if (before != 2 * latest)
        {
            return FrameRead.Torn;
        }

        Interlocked.MemoryBarrier();
        var read = new FrameInfo(latest, _view.ReadInt32(buffer + FrameRingLayout.BufferWidthOffset), _view.ReadInt32(buffer + FrameRingLayout.BufferHeightOffset), _view.ReadInt32(buffer + FrameRingLayout.BufferStrideOffset));
        if (read.Length < 0 || read.Length > _capacity)
        {
            return FrameRead.Torn;
        }

        if (destination.Length < read.Length)
        {
            return FrameRead.TooSmall;
        }

        _view.SafeMemoryMappedViewHandle.ReadSpan((ulong)(_view.PointerOffset + buffer + FrameRingLayout.BufferHeaderSize), destination[..read.Length]);
        Interlocked.MemoryBarrier();
        if (_view.ReadInt64(buffer + FrameRingLayout.BufferSequenceOffset) != before)
        {
            return FrameRead.Torn;
        }

        frame = read;
        return FrameRead.Read;
    }

    public void Dispose()
    {
        _view.Dispose();
        _map.Dispose();
    }
}

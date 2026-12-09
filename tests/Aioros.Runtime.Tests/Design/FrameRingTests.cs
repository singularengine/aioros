using System.IO.MemoryMappedFiles;
using Aioros.Runtime.Design;

namespace Aioros.Runtime.Tests.Design;

public sealed class FrameRingTests : IDisposable
{
    private const int Width = 64;

    private const int Height = 32;

    private const int Stride = Width * 4;

    private readonly string _path = Path.Combine(Path.GetTempPath(), "aioros-ring-" + Guid.NewGuid().ToString("N"));

    public void Dispose() => File.Delete(_path);

    private static byte[] Frame(byte value, int width = Width, int height = Height) => Enumerable.Repeat(value, width * 4 * height).ToArray();

    [Fact]
    [Trait("AC", "RENDERER-01")]
    public void AWrittenFrameIsReadBackWhole()
    {
        using var writer = FrameRingWriter.Create(_path, Stride * Height);
        using var reader = FrameRingReader.Open(_path);
        var copy = new byte[Stride * Height];

        var first = writer.Write(Frame(7), Width, Height, Stride);
        var read = reader.Read(copy, out var frame);
        var firstPixels = copy.ToArray();
        writer.Write(Frame(9), Width, Height, Stride);
        var again = reader.Read(copy, out var second);

        Assert.Equal((FrameWrite.Written, FrameRead.Read), (first, read));
        Assert.Equal(new FrameInfo(1, Width, Height, Stride), frame);
        Assert.Equal(Frame(7), firstPixels);
        Assert.Equal((FrameRead.Read, new FrameInfo(2, Width, Height, Stride)), (again, second));
        Assert.Equal(Frame(9), copy);
    }

    [Fact]
    [Trait("AC", "RENDERER-02")]
    public void AReaderBeforeAnyFrameGetsNone()
    {
        using var writer = FrameRingWriter.Create(_path, Stride * Height);
        using var reader = FrameRingReader.Open(_path);
        var copy = new byte[Stride * Height];

        var read = reader.Read(copy, out var frame);

        Assert.Equal((FrameRead.NoFrame, default(FrameInfo)), (read, frame));
        Assert.All(copy, static value => Assert.Equal(0, value));
        Assert.Equal(0, reader.Sequence);
    }

    [Fact]
    [Trait("AC", "RENDERER-03")]
    public void AFrameLargerThanTheRingIsRefused()
    {
        using var writer = FrameRingWriter.Create(_path, Stride * Height);
        using var reader = FrameRingReader.Open(_path);
        writer.Write(Frame(3), Width, Height, Stride);
        var copy = new byte[Stride * Height];

        var refused = writer.Write(Frame(4, Width * 2, Height * 2), Width * 2, Height * 2, Stride * 2);
        var read = reader.Read(copy, out var frame);

        Assert.Equal(FrameWrite.TooLarge, refused);
        Assert.Equal((FrameRead.Read, 1L), (read, frame.Sequence));
        Assert.Equal(Frame(3), copy);
    }

    [Fact]
    [Trait("AC", "RENDERER-04")]
    public void AFrameIdenticalToTheLastIsNotWritten()
    {
        using var writer = FrameRingWriter.Create(_path, Stride * Height);
        writer.Write(Frame(5), Width, Height, Stride);

        var again = writer.Write(Frame(5), Width, Height, Stride);

        Assert.Equal((FrameWrite.Unchanged, 1L), (again, writer.Sequence));
    }

    [Fact]
    [Trait("AC", "RENDERER-05")]
    public void ATornReadIsDetected()
    {
        using var writer = FrameRingWriter.Create(_path, Stride * Height);
        using var reader = FrameRingReader.Open(_path);
        var copy = new byte[Stride * Height];
        writer.Write(Frame(1), Width, Height, Stride);
        var first = FrameRingLayout.BufferOffset(Stride * Height, 1);

        using (var map = MemoryMappedFile.CreateFromFile(_path, FileMode.Open, null, 0, MemoryMappedFileAccess.ReadWrite))
        using (var view = map.CreateViewAccessor())
        {
            view.Write(first + FrameRingLayout.BufferSequenceOffset, 3L);
        }

        var writing = reader.Read(copy, out _);
        writer.Write(Frame(2), Width, Height, Stride);
        writer.Write(Frame(3), Width, Height, Stride);
        using (var map = MemoryMappedFile.CreateFromFile(_path, FileMode.Open, null, 0, MemoryMappedFileAccess.ReadWrite))
        using (var view = map.CreateViewAccessor())
        {
            view.Write(FrameRingLayout.LatestOffset, 1L);
        }

        var lapped = reader.Read(copy, out _);

        Assert.Equal((FrameRead.Torn, FrameRead.Torn), (writing, lapped));
    }

    [Fact]
    [Trait("AC", "RENDERER-06")]
    public void WritingAndReadingAllocateNothing()
    {
        using var writer = FrameRingWriter.Create(_path, Stride * Height);
        using var reader = FrameRingReader.Open(_path);
        var frames = Enumerable.Range(0, 101).Select(static value => Frame((byte)value)).ToArray();
        var copy = new byte[Stride * Height];
        writer.Write(frames[0], Width, Height, Stride);
        reader.Read(copy, out _);
        var read = 0;

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 1; index < frames.Length; index++)
        {
            writer.Write(frames[index], Width, Height, Stride);
            read += reader.Read(copy, out _) == FrameRead.Read ? 1 : 0;
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal((100, 0L), (read, allocated));
        Assert.Equal(frames[100], copy);
    }
}

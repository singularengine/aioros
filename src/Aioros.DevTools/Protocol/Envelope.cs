using System.Buffers;
using System.Buffers.Text;
using System.Text.Json;
using Aioros.DevTools.Pages;

namespace Aioros.DevTools.Protocol;

/// <summary>
/// A message from Chromium read without allocating: its <c>id</c> (an answer) or <c>method</c> (an event), its
/// <c>sessionId</c>, and where its <c>params</c>, <c>result</c> and <c>error</c> objects are, whatever their order.
/// </summary>
internal readonly ref struct Envelope
{
    private Envelope(int id, ReadOnlySpan<byte> method, ReadOnlySpan<byte> session, ReadOnlySpan<byte> parameters, ReadOnlySpan<byte> result, ReadOnlySpan<byte> error)
    {
        Id = id;
        Method = method;
        Session = session;
        Params = parameters;
        Result = result;
        Error = error;
    }

    public int Id { get; }

    public ReadOnlySpan<byte> Method { get; }

    public ReadOnlySpan<byte> Session { get; }

    public ReadOnlySpan<byte> Params { get; }

    public ReadOnlySpan<byte> Result { get; }

    public ReadOnlySpan<byte> Error { get; }

    public static Envelope Read(ReadOnlySpan<byte> json)
    {
        var reader = new Utf8JsonReader(json);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            return default;
        }

        var id = 0;
        Range method = default, session = default, parameters = default, result = default, error = default;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (reader.ValueTextEquals("id"u8))
            {
                reader.Read();
                id = reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var number) ? number : 0;
            }
            else if (reader.ValueTextEquals("method"u8))
            {
                method = Value(ref reader);
            }
            else if (reader.ValueTextEquals("sessionId"u8))
            {
                session = Value(ref reader);
            }
            else
            {
                Member(ref reader, ref parameters, ref result, ref error);
            }
        }

        return new Envelope(id, json[method], json[session], json[parameters], json[result], json[error]);
    }

    private static void Member(ref Utf8JsonReader reader, ref Range parameters, ref Range result, ref Range error)
    {
        if (reader.ValueTextEquals("params"u8))
        {
            parameters = Value(ref reader);
        }
        else if (reader.ValueTextEquals("result"u8))
        {
            result = Value(ref reader);
        }
        else if (reader.ValueTextEquals("error"u8))
        {
            error = Value(ref reader);
        }
        else
        {
            reader.Read();
            reader.Skip();
        }
    }

    private static Range Value(ref Utf8JsonReader reader)
    {
        reader.Read();
        if (reader.TokenType == JsonTokenType.String)
        {
            var start = (int)reader.TokenStartIndex + 1;
            return start..(start + reader.ValueSpan.Length);
        }

        var first = (int)reader.TokenStartIndex;
        reader.Skip();
        return first..(int)reader.BytesConsumed;
    }
}

/// <summary>A <c>Page.screencastFrame</c>'s parameters: its JPEG decoded into a reused buffer, its metadata and its frame number.</summary>
internal static class ScreencastFrames
{
    /// <summary>Decodes the frame in <paramref name="parameters"/> into <paramref name="buffer"/>, grown from the shared pool when too small; false for a malformed frame.</summary>
    public static bool TryRead(ReadOnlySpan<byte> parameters, ref byte[] buffer, ref byte[] scratch, out int length, out ScreencastMetadata metadata, out int frame)
    {
        length = 0;
        frame = 0;
        metadata = default;
        var found = false;
        var reader = new Utf8JsonReader(parameters);
        reader.Read();
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (reader.ValueTextEquals("data"u8))
            {
                reader.Read();
                found = Decode(ref reader, ref buffer, ref scratch, out length);
            }
            else if (reader.ValueTextEquals("sessionId"u8))
            {
                reader.Read();
                frame = reader.GetInt32();
            }
            else if (reader.ValueTextEquals("metadata"u8))
            {
                metadata = Metadata(ref reader);
            }
            else
            {
                reader.Read();
                reader.Skip();
            }
        }

        return found;
    }

    private static bool Decode(ref Utf8JsonReader reader, ref byte[] buffer, ref byte[] scratch, out int length)
    {
        ReadOnlySpan<byte> base64;
        if (reader.ValueIsEscaped)
        {
            Ensure(ref scratch, reader.ValueSpan.Length);
            base64 = scratch.AsSpan(0, reader.CopyString(scratch));
        }
        else
        {
            base64 = reader.ValueSpan;
        }

        Ensure(ref buffer, Base64.GetMaxDecodedFromUtf8Length(base64.Length));
        var status = Base64.DecodeFromUtf8(base64, buffer, out _, out length);
        return status == OperationStatus.Done;
    }

    private static ScreencastMetadata Metadata(ref Utf8JsonReader reader)
    {
        reader.Read();
        double width = 0, height = 0, top = 0, scale = 1, scrollX = 0, scrollY = 0, timestamp = 0;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.ValueSpan;
            reader.Read();
            var value = reader.TokenType == JsonTokenType.Number ? reader.GetDouble() : 0;
            if (name.SequenceEqual("deviceWidth"u8))
            {
                width = value;
            }
            else if (name.SequenceEqual("deviceHeight"u8))
            {
                height = value;
            }
            else if (name.SequenceEqual("offsetTop"u8))
            {
                top = value;
            }
            else if (name.SequenceEqual("pageScaleFactor"u8))
            {
                scale = value;
            }
            else if (name.SequenceEqual("scrollOffsetX"u8))
            {
                scrollX = value;
            }
            else if (name.SequenceEqual("scrollOffsetY"u8))
            {
                scrollY = value;
            }
            else if (name.SequenceEqual("timestamp"u8))
            {
                timestamp = value;
            }
        }

        return new ScreencastMetadata(width, height, top, scale, scrollX, scrollY, timestamp);
    }

    private static void Ensure(ref byte[] buffer, int length)
    {
        if (buffer.Length >= length)
        {
            return;
        }

        if (buffer.Length > 0)
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        buffer = ArrayPool<byte>.Shared.Rent(length);
    }
}

using System.Buffers;
using System.Text.Json;

namespace Aioros.DevTools.Protocol;

/// <summary>A message relayed between a browser's connection and another process's session, its id and session rewritten.</summary>
internal static class Messages
{
    /// <summary><paramref name="message"/> with <paramref name="id"/> (none when zero) and <paramref name="session"/> (none when null) in place of its own, every other member kept as it was.</summary>
    public static Outgoing Rewrite(ReadOnlySpan<byte> message, int id, string? session)
    {
        var buffer = new ArrayBufferWriter<byte>(message.Length + 64);
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            if (id != 0)
            {
                json.WriteNumber("id"u8, id);
            }

            if (session is not null)
            {
                json.WriteString("sessionId"u8, session);
            }

            var reader = new Utf8JsonReader(message);
            reader.Read();
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                if (!reader.ValueTextEquals("id"u8) && !reader.ValueTextEquals("sessionId"u8))
                {
                    json.WritePropertyName(reader.ValueSpan);
                    reader.Read();
                    var first = (int)reader.TokenStartIndex;
                    reader.Skip();
                    json.WriteRawValue(message[first..(int)reader.BytesConsumed], skipInputValidation: true);
                    continue;
                }

                reader.Read();
                reader.Skip();
            }

            json.WriteEndObject();
        }

        var bytes = ArrayPool<byte>.Shared.Rent(buffer.WrittenCount);
        buffer.WrittenSpan.CopyTo(bytes);
        return new Outgoing(bytes, buffer.WrittenCount);
    }
}

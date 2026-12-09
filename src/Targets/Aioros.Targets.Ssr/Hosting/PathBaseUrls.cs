using System.Buffers;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Hosting;

/// <summary>
/// Writes an app served under a sub-path (<c>app.UsePathBase("/sample")</c>) under it: in the framework's HTML, event
/// streams and plan templates, every root-absolute URL (<c>href="/about"</c>, <c>action="/save"</c>,
/// <c>url(/_aioros/fonts/…)</c>, and <c>href=\"/about\"</c> in JSON) gets the request's <c>PathBase</c>, as Next.js's
/// <c>basePath</c> prefixes its assets and links, the base percent-encoded; a protocol-relative URL (<c>//cdn</c>) is left as it is. Plans stay the
/// same for every base, and an app without one pays nothing.
/// </summary>
public static class PathBaseUrls
{
    public static IApplicationBuilder UseAiorosPathBase(this IApplicationBuilder app) => app.Use(static async (http, next) =>
    {
        if (http.Request.PathBase is not { HasValue: true } pathBase)
        {
            await next(http);
            return;
        }

        var original = http.Response.Body;
        var urls = new UrlStream(original, Encoding.UTF8.GetBytes(Escaped(pathBase.Value)), http.Response);
        http.Response.Body = urls;
        try
        {
            await next(http);
            await urls.CompleteAsync(http.RequestAborted);
        }
        finally
        {
            http.Response.Body = original;
        }
    });

    /// <summary>
    /// The base as it is written in a URL: each segment percent-encoded but its unreserved characters, so a base a request
    /// sets (<c>X-Forwarded-Prefix</c>) never closes the attribute, JSON string or <c>url(…)</c> it is written in.
    /// </summary>
    internal static string Escaped(string pathBase) => string.Join('/', pathBase.Split('/').Select(Uri.EscapeDataString));

    /// <summary>
    /// Inserts <paramref name="pathBase"/> before the slash of each root-absolute URL in <paramref name="data"/> whose start
    /// is before <paramref name="cut"/>, writing what it decided to <paramref name="output"/>; returns how much of the data
    /// it consumed, the rest being held until more arrives, so a URL split between two writes is still found.
    /// </summary>
    internal static int Rewrite(ReadOnlySpan<byte> data, int cut, ReadOnlySpan<byte> pathBase, IBufferWriter<byte> output)
    {
        var written = 0;
        var start = 0;
        while (start < cut)
        {
            if (Slash(data[start..]) is not { } length || start + length >= data.Length || data[start + length] == (byte)'/')
            {
                start++;
                continue;
            }

            var slash = start + length - 1;
            output.Write(data[written..slash]);
            output.Write(pathBase);
            written = slash;
            start = slash + 1;
        }

        var held = Math.Max(written, cut);
        output.Write(data[written..held]);
        return held;
    }

    /// <summary>The length of the URL's opening that starts <paramref name="data"/>, up to and with its slash, or none.</summary>
    private static int? Slash(ReadOnlySpan<byte> data) =>
        data.StartsWith("=\"/"u8) ? 3 : data.StartsWith("=\\\"/"u8) ? 4 : data.StartsWith("url(/"u8) ? 5 : null;

    /// <summary>The response's body, rewritten when it is HTML, an event stream or JSON that its handler did not compress.</summary>
    private sealed class UrlStream(Stream inner, byte[] pathBase, HttpResponse response) : Stream
    {
        private const int Longest = 6;

        private byte[] _held = [];
        private bool? _rewrites;

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("Write the response asynchronously.");

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!Rewrites())
            {
                await inner.WriteAsync(buffer, cancellationToken);
                return;
            }

            var data = Joined(buffer.Span);
            var output = new ArrayBufferWriter<byte>(data.Length + pathBase.Length);
            var consumed = Rewrite(data, Math.Max(0, data.Length - Longest), pathBase, output);
            _held = data[consumed..];
            await inner.WriteAsync(output.WrittenMemory, cancellationToken);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override void Flush() => throw new NotSupportedException("Flush the response asynchronously.");

        public override async Task FlushAsync(CancellationToken cancellationToken)
        {
            await ReleaseAsync(Opening(_held), cancellationToken);
            await inner.FlushAsync(cancellationToken);
        }

        public Task CompleteAsync(CancellationToken cancellationToken) => ReleaseAsync(0, cancellationToken);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        /// <summary>Writes what is held but its last <paramref name="kept"/> bytes, which may open a URL the next write completes.</summary>
        private async Task ReleaseAsync(int kept, CancellationToken cancellationToken)
        {
            if (_held.Length == kept)
            {
                return;
            }

            var output = new ArrayBufferWriter<byte>(_held.Length + pathBase.Length);
            var consumed = Rewrite(_held, _held.Length - kept, pathBase, output);
            _held = _held[consumed..];
            await inner.WriteAsync(output.WrittenMemory, cancellationToken);
        }

        /// <summary>How many of the last bytes could open a URL whose slash or the byte after it has not arrived yet.</summary>
        private static int Opening(ReadOnlySpan<byte> held)
        {
            for (var kept = Math.Min(held.Length, Longest - 1); kept > 0; kept--)
            {
                var tail = held[^kept..];
                if ("=\"/"u8.StartsWith(tail) || "=\\\"/"u8.StartsWith(tail) || "url(/"u8.StartsWith(tail))
                {
                    return kept;
                }
            }

            return 0;
        }

        private byte[] Joined(ReadOnlySpan<byte> buffer)
        {
            var data = new byte[_held.Length + buffer.Length];
            _held.CopyTo(data, 0);
            buffer.CopyTo(data.AsSpan(_held.Length));
            return data;
        }

        private bool Rewrites()
        {
            if (_rewrites is { } decided)
            {
                return decided;
            }

            var type = response.ContentType ?? string.Empty;
            var rewrites = response.Headers.ContentEncoding.Count == 0
                && (type.StartsWith("text/html", StringComparison.OrdinalIgnoreCase)
                    || type.StartsWith("text/event-stream", StringComparison.OrdinalIgnoreCase)
                    || type.StartsWith("application/json", StringComparison.OrdinalIgnoreCase));
            if (rewrites && !response.HasStarted)
            {
                response.ContentLength = null;
            }

            _rewrites = rewrites;
            return rewrites;
        }
    }
}

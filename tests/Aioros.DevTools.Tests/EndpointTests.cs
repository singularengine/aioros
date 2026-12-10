using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;
using Aioros.DevTools.Attaching;
using Microsoft.Extensions.Time.Testing;

namespace Aioros.DevTools.Tests;

public sealed class EndpointTests
{
    [Fact]
    [Trait("AC", "DEVTOOLS-19")]
    public async Task AHandshakeTooLongOrTooSlowIsDroppedAsync()
    {
        var clock = new TimerClock();
        await using var wire = Wire.Browser();
        await using var endpoints = new TargetEndpoints(wire.Connection, clock);
        endpoints.Open("T");

        using var silent = new TcpClient();
        await silent.ConnectAsync(IPAddress.Loopback, endpoints.Port, Browsers.Cancel);
        var budget = await clock.Timers.Reader.ReadAsync(Browsers.Cancel);
        clock.Advance(budget);
        var silentAnswer = await AnswerAsync(silent);

        using var padded = new TcpClient();
        await padded.ConnectAsync(IPAddress.Loopback, endpoints.Port, Browsers.Cancel);
        await padded.GetStream().WriteAsync(Encoding.ASCII.GetBytes("GET /devtools/page/T HTTP/1.1\r\nX-Padding: " + new string('a', TargetEndpoints.HandshakeLimit - 41)), Browsers.Cancel);
        var paddedAnswer = await AnswerAsync(padded);

        Assert.Equal(TimeSpan.FromSeconds(10), budget);
        Assert.StartsWith("HTTP/1.1 408 Request Timeout\r\n", silentAnswer, StringComparison.Ordinal);
        Assert.StartsWith("HTTP/1.1 431 Request Header Fields Too Large\r\n", paddedAnswer, StringComparison.Ordinal);
        Assert.Empty(wire.Written());
    }

    private static async Task<string> AnswerAsync(TcpClient client)
    {
        using var reader = new StreamReader(client.GetStream(), Encoding.ASCII);
        return await reader.ReadToEndAsync(Browsers.Cancel);
    }

    private sealed class TimerClock : TimeProvider
    {
        private readonly FakeTimeProvider _time = new();

        public Channel<TimeSpan> Timers { get; } = Channel.CreateUnbounded<TimeSpan>();

        public override long TimestampFrequency => _time.TimestampFrequency;

        public void Advance(TimeSpan delta) => _time.Advance(delta);

        public override DateTimeOffset GetUtcNow() => _time.GetUtcNow();

        public override long GetTimestamp() => _time.GetTimestamp();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = _time.CreateTimer(callback, state, dueTime, period);
            Timers.Writer.TryWrite(dueTime);
            return timer;
        }
    }
}

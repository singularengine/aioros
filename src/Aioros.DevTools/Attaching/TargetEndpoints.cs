using System.Collections.Immutable;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using Aioros.DevTools.Protocol;

namespace Aioros.DevTools.Attaching;

/// <summary>
/// The tool's own endpoint for its targets, on the loopback address: another process opens
/// <c>ws://127.0.0.1:&lt;port&gt;/devtools/page/&lt;id&gt;?token=&lt;token&gt;</c> and is relayed to that target alone
/// (<see cref="AttachedTarget"/>). A connection without the token, with an <c>Origin</c> (a web page's), to a target the tool
/// did not open, or whose handshake is longer than <see cref="HandshakeLimit"/> bytes or slower than
/// <see cref="HandshakeBudget"/>, is refused before it reaches the browser.
/// </summary>
internal sealed class TargetEndpoints : IAsyncDisposable
{
    public const int HandshakeLimit = 8192;

    public static readonly TimeSpan HandshakeBudget = TimeSpan.FromSeconds(10);

    private const string Prefix = "/devtools/page/";

    private readonly DevToolsConnection _browser;

    private readonly TimeProvider _time;

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    private readonly CancellationTokenSource _stop = new();

    private readonly string _token = RandomNumberGenerator.GetHexString(64, lowercase: true);

    private readonly Task _accepting;

    private ImmutableHashSet<string> _targets = ImmutableHashSet.Create<string>(StringComparer.Ordinal);

    private ImmutableHashSet<Task> _clients = [];

    public TargetEndpoints(DevToolsConnection browser, TimeProvider time)
    {
        _browser = browser;
        _time = time;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _accepting = Task.Run(AcceptAsync, CancellationToken.None);
    }

    public int Port { get; }

    /// <summary>Admits connections to <paramref name="target"/> and answers its endpoint.</summary>
    public Uri Open(string target)
    {
        ImmutableInterlocked.Update(ref _targets, static (targets, added) => targets.Add(added), target);
        return new Uri($"ws://127.0.0.1:{Port}{Prefix}{Uri.EscapeDataString(target)}?token={_token}");
    }

    /// <summary>Admits no more connections to <paramref name="target"/>.</summary>
    public void Close(string target) => ImmutableInterlocked.Update(ref _targets, static (targets, removed) => targets.Remove(removed), target);

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        await _accepting;
        await Task.WhenAll(Volatile.Read(ref _clients));
        _stop.Dispose();
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token);
            }
            catch (Exception failure) when (failure is SocketException or OperationCanceledException or ObjectDisposedException)
            {
                return;
            }

            var serving = Task.Run(() => ServeAsync(client), CancellationToken.None);
            ImmutableInterlocked.Update(ref _clients, static (clients, added) => clients.Add(added), serving);
            _ = serving.ContinueWith(done => ImmutableInterlocked.Update(ref _clients, static (clients, removed) => clients.Remove(removed), done), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            var stream = client.GetStream();
            try
            {
                var (status, key, session) = await HandshakeAsync(stream);
                if (session is null)
                {
                    await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"), _stop.Token);
                    return;
                }

                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {Accept(key)}\r\n\r\n"), _stop.Token);
                var socket = WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true, KeepAliveInterval = TimeSpan.Zero });
                await using var attached = new AttachedTarget(_browser, socket, session, _stop.Token);
                await attached.RunAsync();
            }
            catch (Exception failure) when (failure is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
            }
        }
    }

#pragma warning disable CA5350, S4790
    private static string Accept(string key) => Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
#pragma warning restore CA5350, S4790

    private async Task<(string Status, string Key, string? Session)> HandshakeAsync(NetworkStream stream)
    {
        var buffer = new byte[HandshakeLimit + 1];
        var length = 0;
        using var budget = new CancellationTokenSource(HandshakeBudget, _time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(budget.Token, _stop.Token);
        try
        {
            while (buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8) is var end && end < 0)
            {
                if (length == buffer.Length)
                {
                    return ("431 Request Header Fields Too Large", string.Empty, null);
                }

                var read = await stream.ReadAsync(buffer.AsMemory(length), either.Token);
                if (read == 0)
                {
                    return ("400 Bad Request", string.Empty, null);
                }

                length += read;
            }
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested && !_stop.IsCancellationRequested)
        {
            return ("408 Request Timeout", string.Empty, null);
        }

        return await AdmitAsync(Encoding.ASCII.GetString(buffer, 0, length).Split("\r\n"));
    }

    private async Task<(string Status, string Key, string? Session)> AdmitAsync(string[] lines)
    {
        var request = lines[0].Split(' ');
        var headers = lines.Skip(1).Select(static line => line.Split(':', 2)).Where(static header => header.Length == 2)
            .ToLookup(static header => header[0].Trim(), static header => header[1].Trim(), StringComparer.OrdinalIgnoreCase);
        var key = headers["Sec-WebSocket-Key"].FirstOrDefault();
        if (request is not ["GET", var target, "HTTP/1.1"] || key is null || !headers["Upgrade"].Contains("websocket", StringComparer.OrdinalIgnoreCase))
        {
            return ("400 Bad Request", string.Empty, null);
        }

        var query = target.IndexOf('?', StringComparison.Ordinal);
        var path = query < 0 ? target : target[..query];
        var token = query < 0 ? string.Empty : target[(query + 1)..].Split('&').Where(static part => part.StartsWith("token=", StringComparison.Ordinal)).Select(static part => part["token=".Length..]).FirstOrDefault() ?? string.Empty;
        if (headers.Contains("Origin") || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(_token)))
        {
            return ("403 Forbidden", string.Empty, null);
        }

        var id = path.StartsWith(Prefix, StringComparison.Ordinal) ? Uri.UnescapeDataString(path[Prefix.Length..]) : string.Empty;
        if (!Volatile.Read(ref _targets).Contains(id))
        {
            return ("404 Not Found", string.Empty, null);
        }

        try
        {
            var attached = await _browser.SendAsync(null, "Target.attachToTarget", json =>
            {
                json.WriteString("targetId"u8, id);
                json.WriteBoolean("flatten"u8, true);
            }, _stop.Token);
            return ("101 Switching Protocols", key, attached.GetProperty("sessionId").GetString());
        }
        catch (DevToolsException)
        {
            return ("404 Not Found", string.Empty, null);
        }
    }
}

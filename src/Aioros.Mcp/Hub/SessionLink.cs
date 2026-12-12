using System.Net;
using System.Net.Http.Headers;

namespace Aioros.Mcp.Hub;

/// <summary>
/// The bridge's session with the hub, which a refused request renews once: when the hub stops admitting the session's
/// token, the session is opened again under the same name, and a refusal of that is kept for the bridge to end on.
/// </summary>
internal sealed class SessionLink(HubSession session, string name, HttpMessageHandler http)
{
    private readonly TaskCompletionSource<HubRefusal> _refused = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private HubSession _session = session;

    private Renewal? _renewal;

    public HubSession Session => Volatile.Read(ref _session);

    /// <summary>Completes with the hub's refusal when it refuses to open the session again.</summary>
    public Task<HubRefusal> Refused => _refused.Task;

    /// <summary>
    /// The session that replaces <paramref name="failed"/>: one opened again once for every request it refused, or the one
    /// already opened in its place; none when the hub refuses or does not answer.
    /// </summary>
    public async Task<HubSession?> RenewAsync(HubSession failed, CancellationToken cancellationToken)
    {
        while (true)
        {
            var running = Volatile.Read(ref _renewal);
            if (running is not null && ReferenceEquals(running.Failed, failed))
            {
                return await running.Next.Task;
            }

            if (!ReferenceEquals(Session, failed))
            {
                return Session;
            }

            var mine = new Renewal(failed, new TaskCompletionSource<HubSession?>(TaskCreationOptions.RunContinuationsAsynchronously));
            if (!ReferenceEquals(Interlocked.CompareExchange(ref _renewal, mine, running), running))
            {
                continue;
            }

            var opening = await HubSession.OpenAsync(failed.Hub, name, failed.User, http, cancellationToken);
            if (opening.Session is { } next)
            {
                Volatile.Write(ref _session, next);
            }
            else if (opening.Refusal is { } refusal)
            {
                _refused.TrySetResult(refusal);
            }

            mine.Next.TrySetResult(opening.Session);
            return opening.Session;
        }
    }

    private sealed record Renewal(HubSession Failed, TaskCompletionSource<HubSession?> Next);
}

/// <summary>
/// Sends every request to the hub with the current session's token, and a request the hub refuses (<c>401</c>) once more
/// with the session opened again in its place; a request refused again is answered as the hub answered it. An
/// <c>initialize</c> goes with the protocol version its own body declares (<see cref="HandshakeVersion"/>).
/// </summary>
internal sealed class SessionAuthorization(SessionLink link, HttpMessageHandler inner) : HttpMessageHandler
{
    private readonly HttpMessageInvoker _inner = new(inner, disposeHandler: false);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        var session = link.Session;
        using var first = Copy(request, body, session.Token);
        var response = await _inner.SendAsync(first, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized || await link.RenewAsync(session, cancellationToken) is not { } renewed)
        {
            return response;
        }

        response.Dispose();
        using var again = Copy(request, body, renewed.Token);
        return await _inner.SendAsync(again, cancellationToken);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }

    private static HttpRequestMessage Copy(HttpRequestMessage request, byte[]? body, string token)
    {
        var copy = new HttpRequestMessage(request.Method, request.RequestUri) { Version = request.Version, VersionPolicy = request.VersionPolicy };
        foreach (var (header, values) in request.Headers)
        {
            copy.Headers.TryAddWithoutValidation(header, values);
        }

        copy.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            copy.Content = new ByteArrayContent(body);
            foreach (var (header, values) in request.Content!.Headers)
            {
                copy.Content.Headers.TryAddWithoutValidation(header, values);
            }

            HandshakeVersion.Match(copy, body);
        }

        return copy;
    }
}

using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Live;

/// <summary>
/// The heartbeat of a live stream: due once the stream has sent nothing for <see cref="SsrOptions.LiveHeartbeat"/>,
/// measured from its last write, so a proxy's idle timeout never cuts a quiet stream (SignalR's keep-alive). One stream
/// owns it; a zero interval never beats.
/// </summary>
internal sealed class Heartbeat(TimeSpan interval, TimeProvider time) : IDisposable
{
    private static readonly Task Never = new TaskCompletionSource().Task;

    private CancellationTokenSource? _quiet;
    private Task? _beat;

    public static Heartbeat For(HttpContext http) => new(
        http.RequestServices.GetService<SsrOptions>()?.LiveHeartbeat ?? SsrOptions.DefaultLiveHeartbeat,
        http.RequestServices.GetService<TimeProvider>() ?? TimeProvider.System);

    /// <summary>Cancelled when the beat is due.</summary>
    public CancellationToken Quiet => Started()?.Token ?? CancellationToken.None;

    /// <summary>Completes when the beat is due.</summary>
    public Task Beat => _beat ??= Started() is { } quiet ? DueAsync(quiet.Token) : Never;

    /// <summary>Whether the beat is due.</summary>
    public bool Due => _quiet?.IsCancellationRequested == true;

    /// <summary>Starts the next interval over: the stream has just written.</summary>
    public void Sent()
    {
        _quiet?.Dispose();
        (_quiet, _beat) = (null, null);
    }

    public void Dispose() => Sent();

    private static Task DueAsync(CancellationToken quiet)
    {
        var due = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        quiet.UnsafeRegister(static state => ((TaskCompletionSource)state!).TrySetResult(), due);
        return due.Task;
    }

    private CancellationTokenSource? Started() => interval > TimeSpan.Zero ? _quiet ??= new CancellationTokenSource(interval, time) : null;
}

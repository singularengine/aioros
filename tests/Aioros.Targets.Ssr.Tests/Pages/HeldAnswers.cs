using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Tests.Pages;

/// <summary>A post's answer the server holds once it is written, until the test releases it.</summary>
internal sealed record Hold(TaskCompletionSource Answered, TaskCompletionSource Release);

/// <summary>Holds the answer of the post that follows each <see cref="Next"/>, letting every other request through.</summary>
internal sealed class HeldAnswers
{
    private Hold? _next;

    public Hold Next()
    {
        var hold = new Hold(new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously), new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        Volatile.Write(ref _next, hold);
        return hold;
    }

    public async Task HoldAsync(HttpContext http, RequestDelegate next)
    {
        if (!HttpMethods.IsPost(http.Request.Method) || Interlocked.Exchange(ref _next, null) is not { } hold)
        {
            await next(http);
            return;
        }

        var body = http.Response.Body;
        using var written = new MemoryStream();
        http.Response.Body = written;
        await next(http);
        hold.Answered.SetResult();
        await hold.Release.Task;
        http.Response.Body = body;
        written.Position = 0;
        await written.CopyToAsync(body, http.RequestAborted);
    }
}

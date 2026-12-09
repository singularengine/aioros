using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aioros.Mcp.Preview;

namespace Aioros.Mcp.Editing;

/// <summary>
/// Talks to the running app's design endpoints with the development token, starting the preview first when it is not
/// running, so every tool that needs the app finds it; with a design user (<c>name; role, role</c>), every request carries
/// it, so guarded pages are checked and captured as that user.
/// </summary>
public sealed class AppClient(IPreview preview, HttpMessageHandler handler, string token, string? designUser = null)
{
    public const string TokenHeader = "X-Aioros-Development-Token";

    public const string DesignUserHeader = "X-Aioros-Design-User";

    public const string Design = "/_aioros/design";

    public const string Capture = "/_aioros/capture";

    public IPreview Preview => preview;

    /// <summary>The running app's address; none while it is stopped.</summary>
    public Uri? Address => preview.Status.Address;

    public Task<AppAnswer> GetAsync(string path, CancellationToken cancellationToken) => SendAsync(HttpMethod.Get, path, null, cancellationToken);

    public Task<AppAnswer> PostAsync(string path, JsonObject body, CancellationToken cancellationToken) => SendAsync(HttpMethod.Post, path, body, cancellationToken);

    /// <summary>The engine's capture of a path: its frame, and its laid-out texts when <paramref name="texts"/> is set.</summary>
    public async Task<AppAnswer> CaptureAsync(string path, Frame frame, bool texts, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var query = $"?path={Uri.EscapeDataString(path)}&width={frame.Width}&height={frame.Height}&theme={Uri.EscapeDataString(frame.Theme)}&state={Uri.EscapeDataString(frame.State)}{(texts ? "&format=json" : string.Empty)}";
        return await SendAsync(HttpMethod.Get, Capture + query, null, cancellationToken);
    }

    private async Task<AppAnswer> SendAsync(HttpMethod method, string path, JsonObject? body, CancellationToken cancellationToken)
    {
        var status = await preview.StartAsync(cancellationToken);
        if (status.Address is not { } address)
        {
            return AppAnswer.NotRunning(status.Output);
        }

        using var client = new HttpClient(handler, disposeHandler: false) { BaseAddress = address };
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add(TokenHeader, token);
        if (designUser is { Length: > 0 })
        {
            request.Headers.Add(DesignUserHeader, designUser);
        }
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return response.Content.Headers.ContentType?.MediaType == "application/json" && bytes.Length > 0
                ? new AppAnswer((int)response.StatusCode, JsonNode.Parse(bytes) as JsonObject, null)
                : new AppAnswer((int)response.StatusCode, null, bytes);
        }
        catch (HttpRequestException failure)
        {
            return AppAnswer.NotRunning(failure.Message);
        }
    }
}

/// <summary>The app's answer: its status and JSON, or its bytes (a frame); status 0 when the app is not running, with its last output.</summary>
public sealed record AppAnswer(int Status, JsonObject? Json, byte[]? Bytes, string? Output = null)
{
    public static AppAnswer NotRunning(string? output) => new(0, null, null, output);

    public bool Running => Status != 0;

    public string? Code => Json?["code"]?.GetValue<string>();
}

/// <summary>How a frame is captured: its size, theme and the interaction state (<c>normal</c>, <c>hover</c>, …).</summary>
public sealed record Frame(int Width = 1280, int Height = 900, string Theme = "light", string State = "normal");

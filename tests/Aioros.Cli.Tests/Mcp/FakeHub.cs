using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Aioros.Cli.Tests.Mcp;

/// <summary>A coordinating server as a hub answers: stateless Streamable HTTP at <c>/mcp</c>, the hub's token for sessions, a session's token for the rest.</summary>
internal sealed class FakeHub : IAsyncDisposable
{
    public const string HubToken = "hub-token";

    public const string SessionToken = "session-token";

    /// <summary>The name whose <c>session_open</c> the hub refuses, as a hub at its session limit does.</summary>
    public const string Refused = "fourth";

    private FakeHub(WebApplication server) => Server = server;

    public WebApplication Server { get; }

    /// <summary>Each tool called, with the bearer it came with and its arguments.</summary>
    public ConcurrentQueue<(string Tool, string Bearer, JsonObject? Arguments)> Calls { get; } = new();

    public HttpMessageHandler Handler => Server.GetTestServer().CreateHandler();

    public static async Task<FakeHub> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddMcpServer().WithHttpTransport(static options => options.Stateless = true).WithTools([typeof(HubTools)]);
        var server = builder.Build();
        var hub = new FakeHub(server);
        server.Use(async (http, next) =>
        {
            var bearer = http.Request.Headers.Authorization.ToString();
            if (bearer is not ("Bearer " + HubToken or "Bearer " + SessionToken))
            {
                http.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            http.Request.EnableBuffering();
            if (await JsonNode.ParseAsync(http.Request.Body, cancellationToken: http.RequestAborted) is JsonObject message && message["method"]?.GetValue<string>() == "tools/call")
            {
                hub.Calls.Enqueue((message["params"]!["name"]!.GetValue<string>(), bearer["Bearer ".Length..], message["params"]!["arguments"] as JsonObject));
            }

            http.Request.Body.Position = 0;
            await next(http);
        });
        server.MapMcp("/mcp");
        await server.StartAsync(TestContext.Current.CancellationToken);
        return hub;
    }

    public async ValueTask DisposeAsync() => await Server.DisposeAsync();

    [McpServerToolType]
    public static class HubTools
    {
        [McpServerTool(Name = "session_open")]
        [Description("Opens a session.")]
        public static CallToolResult SessionOpen(string name) => name == Refused
            ? Aioros.Mcp.Tools.Answers.Refused("session-limit", "The free edition allows three sessions.", new JsonObject { ["limit"] = 3 })
            : Answer(new JsonObject { ["name"] = name + "-1", ["color"] = "#e5484d", ["token"] = SessionToken });

        [McpServerTool(Name = "session_close")]
        [Description("Closes a session.")]
        public static CallToolResult SessionClose(string name) => Answer(new JsonObject { ["closed"] = name });

        [McpServerTool(Name = "hub_echo")]
        [Description("Answers the text.")]
        public static CallToolResult Echo(string text) => Answer(new JsonObject { ["echo"] = "hub: " + text });

        private static CallToolResult Answer(JsonObject answer) => new()
        {
            StructuredContent = System.Text.Json.JsonDocument.Parse(answer.ToJsonString()).RootElement.Clone(),
            Content = [new TextContentBlock { Text = answer.ToJsonString() }],
        };
    }
}

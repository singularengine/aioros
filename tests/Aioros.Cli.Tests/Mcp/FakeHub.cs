using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Aioros.Cli.Tests.Mcp;

/// <summary>
/// A coordinating server as a hub answers: stateless Streamable HTTP at <c>/mcp</c>, the hub's token for sessions, a
/// session's token for the rest; with <c>session_alive</c> when asked, and sessions it can stop admitting.
/// </summary>
internal sealed class FakeHub : IAsyncDisposable
{
    public const string HubToken = "hub-token";

    public const string SessionToken = "session-token";

    /// <summary>The name whose <c>session_open</c> the hub refuses, as a hub at its session limit does.</summary>
    public const string Refused = "fourth";

    private FakeHub(WebApplication server, HubState state)
    {
        Server = server;
        State = state;
    }

    public WebApplication Server { get; }

    public HubState State { get; }

    /// <summary>Each tool called, with the bearer it came with and its arguments.</summary>
    public ConcurrentQueue<(string Tool, string Bearer, JsonObject? Arguments)> Calls => State.Calls;

    public HttpMessageHandler Handler => Server.GetTestServer().CreateHandler();

    public static async Task<FakeHub> StartAsync(bool alive = false, bool user = false)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var state = new HubState();
        builder.Services.AddSingleton(state);
        var mcp = builder.Services.AddMcpServer().WithHttpTransport(static options => options.Stateless = true).WithTools([typeof(HubTools), typeof(GuardTools), user ? typeof(UserOpenTools) : typeof(OpenTools)]);
        if (alive)
        {
            mcp.WithTools([typeof(AliveTools)]);
        }

        var server = builder.Build();
        server.Use(async (http, next) =>
        {
            var bearer = http.Request.Headers.Authorization.ToString();
            if (bearer != "Bearer " + HubToken && !state.Admits(bearer.StartsWith("Bearer ", StringComparison.Ordinal) ? bearer["Bearer ".Length..] : string.Empty))
            {
                http.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            http.Request.EnableBuffering();
            var message = await JsonNode.ParseAsync(http.Request.Body, cancellationToken: http.RequestAborted) as JsonObject;
            if (message?["method"]?.GetValue<string>() is { } method)
            {
                state.Requests.Enqueue((method, http.Request.Headers["MCP-Protocol-Version"].ToString(), message["params"]?["protocolVersion"]?.GetValue<string>()));
            }

            if (message is not null && message["method"]?.GetValue<string>() == "tools/call")
            {
                state.Record(message["params"]!["name"]!.GetValue<string>(), bearer["Bearer ".Length..], message["params"]!["arguments"] as JsonObject);
            }

            http.Request.Body.Position = 0;
            await next(http);
        });
        server.MapMcp("/mcp");
        await server.StartAsync(TestContext.Current.CancellationToken);
        return new FakeHub(server, state);
    }

    public async ValueTask DisposeAsync() => await Server.DisposeAsync();

    /// <summary>The hub's sessions: the tokens it admits, the calls it saw, and whether it refuses a new session.</summary>
    internal sealed class HubState
    {
        private readonly Channel<string> _called = Channel.CreateUnbounded<string>();

        private ImmutableHashSet<string> _admitted = [];

        private int _opened;

        private int _prompts;

        private int _passes;

        private int _session;

        public ConcurrentQueue<(string Tool, string Bearer, JsonObject? Arguments)> Calls { get; } = new();

        /// <summary>Each request's method, with the <c>MCP-Protocol-Version</c> header it came with and the version in its body.</summary>
        public ConcurrentQueue<(string Method, string Header, string? Version)> Requests { get; } = new();

        /// <summary>When set, every later <c>session_open</c> is refused <c>session-limit</c>.</summary>
        public bool RefuseNew { get; set; }

        /// <summary>When set, <c>permission_answer</c> grants nothing, so a guarded call is still refused after it was allowed.</summary>
        public bool IgnoreGrants { get; set; }

        /// <summary>When set, a later <c>session_open</c> answers a token the hub does not admit.</summary>
        public bool AdmitNone { get; set; }

        public bool Admits(string token) => Volatile.Read(ref _admitted).Contains(token);

        /// <summary>Stops admitting a session's token, as a hub does once the session is gone and taken over.</summary>
        public void Expire(string token) => ImmutableInterlocked.Update(ref _admitted, static (set, token) => set.Remove(token), token);

        public string Open()
        {
            var opened = Interlocked.Increment(ref _opened);
            var token = opened == 1 ? SessionToken : SessionToken + "-" + opened;
            if (!AdmitNone)
            {
                ImmutableInterlocked.Update(ref _admitted, static (set, token) => set.Add(token), token);
            }

            return token;
        }

        /// <summary>Grants one guarded call (<c>once</c>) or every later one (<c>session</c>).</summary>
        public void Grant(string decision)
        {
            if (IgnoreGrants)
            {
                return;
            }

            if (decision == "once")
            {
                Interlocked.Increment(ref _passes);
            }
            else if (decision == "session")
            {
                Volatile.Write(ref _session, 1);
            }
        }

        /// <summary>Whether a guarded call may run: the session was granted, or a single grant is left, which it takes.</summary>
        public bool Pass()
        {
            if (Volatile.Read(ref _session) == 1)
            {
                return true;
            }

            var passes = Volatile.Read(ref _passes);
            while (passes > 0)
            {
                var seen = Interlocked.CompareExchange(ref _passes, passes - 1, passes);
                if (seen == passes)
                {
                    return true;
                }

                passes = seen;
            }

            return false;
        }

        public string NextPrompt() => "r-" + Interlocked.Increment(ref _prompts);

        public void Record(string tool, string bearer, JsonObject? arguments)
        {
            Calls.Enqueue((tool, bearer, arguments));
            _called.Writer.TryWrite(tool);
        }

        /// <summary>Waits until <paramref name="tool"/> has been called <paramref name="times"/> times in all.</summary>
        public async Task CalledAsync(string tool, int times)
        {
            while (Calls.Count(call => call.Tool == tool) < times)
            {
                await _called.Reader.ReadAsync(TestContext.Current.CancellationToken);
            }
        }
    }

    [McpServerToolType]
    public static class HubTools
    {
        [McpServerTool(Name = "session_close")]
        [Description("Closes a session.")]
        public static CallToolResult SessionClose(string name) => Answer(new JsonObject { ["closed"] = name });

        [McpServerTool(Name = "hub_echo")]
        [Description("Answers the text.")]
        public static CallToolResult Echo(string text) => Answer(new JsonObject { ["echo"] = "hub: " + text });

        internal static CallToolResult Answer(JsonObject answer) => new()
        {
            StructuredContent = System.Text.Json.JsonElement.Parse(answer.ToJsonString()),
            Content = [new TextContentBlock { Text = answer.ToJsonString() }],
        };
    }

    [McpServerToolType]
    public static class OpenTools
    {
        [McpServerTool(Name = "session_open")]
        [Description("Opens a session.")]
        public static CallToolResult SessionOpen(string name, HubState state) => name == Refused || state.RefuseNew
            ? Aioros.Mcp.Tools.Answers.Refused("session-limit", "The free edition allows three sessions.", new JsonObject { ["limit"] = 3 })
            : HubTools.Answer(new JsonObject { ["name"] = name + "-1", ["color"] = "#e5484d", ["token"] = state.Open() });
    }

    /// <summary>A hub whose <c>session_open</c> accepts a design user: the user and their roles.</summary>
    [McpServerToolType]
    public static class UserOpenTools
    {
        [McpServerTool(Name = "session_open")]
        [Description("Opens a session, as a design user when one is given.")]
        public static CallToolResult SessionOpen(string name, HubState state, string? user = null, string[]? roles = null) => name == Refused || state.RefuseNew
            ? OpenTools.SessionOpen(name, state)
            : HubTools.Answer(new JsonObject
            {
                ["name"] = name + "-1",
                ["color"] = "#e5484d",
                ["token"] = state.Open(),
                ["user"] = user,
                ["roles"] = roles is null ? null : new JsonArray([.. roles.Select(static role => JsonValue.Create(role))]),
            });
    }

    /// <summary>A guarded tool that answers a permission request until <c>permission_answer</c> allows it.</summary>
    [McpServerToolType]
    public static class GuardTools
    {
        [McpServerTool(Name = "hub_guarded")]
        [Description("Takes a screenshot once the person allowed it.")]
        public static CallToolResult Guarded(string text, HubState state) => state.Pass()
            ? HubTools.Answer(new JsonObject { ["guarded"] = "hub: " + text })
            : Aioros.Mcp.Tools.Answers.Refused("permission-required", "Allow billing to take a screenshot on /inbox?", new JsonObject
            {
                ["request"] = state.NextPrompt(),
                ["capability"] = "screenshot",
                ["session"] = "billing",
                ["route"] = "/inbox",
            });

        [McpServerTool(Name = "permission_answer")]
        [Description("Answers a permission request.")]
        public static CallToolResult PermissionAnswer(string request, string decision, HubState state)
        {
            state.Grant(decision);
            return HubTools.Answer(new JsonObject { ["request"] = request, ["decision"] = decision });
        }
    }

    [McpServerToolType]
    public static class AliveTools
    {
        [McpServerTool(Name = "session_alive")]
        [Description("Declares the session's keep-alive interval.")]
        public static CallToolResult SessionAlive(int every) => HubTools.Answer(new JsonObject { ["alive"] = true, ["every"] = every });
    }
}

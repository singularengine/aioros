using System.Collections.Immutable;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Aioros.Functions;
using Aioros.Generators.Tests.Pages;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Functions;
using Microsoft.Extensions.Time.Testing;

namespace Aioros.Generators.Tests.Functions;

public sealed class FunctionParameterNameGeneratorTests
{
    private static readonly string[] Names =
    [
        "access", "http", "Contract", "w", "a", "e", "service", "arguments", "cancellationToken", "context", "request", "services", "result",
        "implementation", "keys", "cache", "memo", "cached", "failure", "recorded", "MemoRecallAsync", "CachedReadAsync", "@class", "@event", "await",
    ];

    private static readonly string Parameters = string.Join(", ", Names.Select(name => "string " + name));

    private static readonly string Values = string.Join(", ", Names);

    private static readonly string Notes = $$"""
        using System.Threading;
        using System.Threading.Tasks;
        using Aioros.Functions;
        using Microsoft.AspNetCore.Authorization;

        namespace Track;

        public interface INotes
        {
            Task<string> ReadAsync({{Parameters}}, CancellationToken token);

            Task<string> RecallAsync({{Parameters}});

            Task ChangeAsync({{Parameters}});
        }

        public sealed class Notes : INotes
        {
            public string Changed { get; private set; } = "";

            [Authorize("admins")]
            [Cached(30)]
            [Reads("note:{access}:{class}:{await}")]
            public Task<string> ReadAsync({{Parameters}}, CancellationToken token) => Task.FromResult(string.Join(",", {{Values}}));

            [AllowAnonymous]
            [Memo]
            [Reads("note:{access}:{class}:{await}")]
            public Task<string> RecallAsync({{Parameters}}) => Task.FromResult(string.Join(",", {{Values}}));

            [AllowAnonymous]
            [Invalidates("note:{access}:{class}:{await}")]
            public Task ChangeAsync({{Parameters}})
            {
                Changed = string.Join(",", {{Values}});
                return Task.CompletedTask;
            }
        }

        public static class Setup
        {
            public static void Compose(Aioros.Hosting.Builder builder) => Microsoft.AspNetCore.Builder.AiorosFunctionRegistration.AddServerFunction<INotes, Notes>(builder);
        }
        """;

    [Fact]
    [Trait("AC", "FUNCTIONS-28")]
    public async Task ParametersMayTakeAnyNameTheGeneratedCodeUsesAsync()
    {
        var result = new GeneratorHarness().Source(ServerFunctionGeneratorTests.Hosting).Source(Notes).Run();
        var assembly = result.Load();
        var group = (ServerFunctionGroup)assembly.GetType("Track.NotesFunctions")!.GetProperty("Group")!.GetValue(null)!;
        var notes = assembly.GetType("Track.INotes")!;
        var implementation = Activator.CreateInstance(assembly.GetType("Track.Notes")!)!;
        var keys = Names.Select(name => name.TrimStart('@')).ToList();
        var sent = keys.Select(key => key + "!").ToArray();
        var expected = string.Join(",", sent);
        var json = "{" + string.Join(",", keys.Select(key => "\"" + char.ToLowerInvariant(key[0]) + key[1..] + "\":\"" + key + "!\"")) + "}";
        using var arguments = JsonDocument.Parse(json);
        var routes = group.Routes.ToDictionary(route => route.Name);
        var server = new Answer();
        var client = group.Client(new HttpClient(server) { BaseAddress = new Uri("http://app.test") });
        var caller = group.InProcess!(implementation);
        ((IKeyedCalls)caller).Keys = new Load();
        ((ICachedCalls)caller).Cache = new DataCache(new DataVersions(), new FakeTimeProvider());
        ((IGuardedCalls)caller).Access = new Allow();
        async Task<object?> CallAsync(object target, string method, params object[] values)
        {
            var task = (Task)notes.GetMethod(method)!.Invoke(target, values)!;
            await task;
            return task.GetType().GetProperty("Result")!.GetValue(task);
        }

        var routed = await routes["read"].Invoke(implementation, arguments.RootElement, CancellationToken.None);
        var recalled = await routes["recall"].Invoke(implementation, arguments.RootElement, CancellationToken.None);
        await CallAsync(client, "ReadAsync", [.. sent, CancellationToken.None]);
        await CallAsync(client, "ChangeAsync", sent);
        var read = await CallAsync(caller, "ReadAsync", [.. sent, CancellationToken.None]);
        var memoized = await CallAsync(caller, "RecallAsync", sent);
        await CallAsync(caller, "ChangeAsync", sent);

        Assert.Empty(result.Diagnostics);
        Assert.Equal((expected, expected), (routed, recalled));
        Assert.Equal((expected, expected), (read, memoized));
        Assert.Equal(expected, implementation.GetType().GetProperty("Changed")!.GetValue(implementation));
        Assert.Equal([json, json], server.Bodies);
        Assert.Contains("\"class\":\"class!\",\"event\":\"event!\",\"await\":\"await!\"", json, StringComparison.Ordinal);
    }

    private sealed class Answer : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            return request.RequestUri!.AbsolutePath.EndsWith("/read", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("\"read\"", Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.NoContent);
        }
    }

    private sealed class Allow : IFunctionAccess
    {
        public ValueTask CheckAsync(ImmutableArray<ServerFunctionAccess> rules) => ValueTask.CompletedTask;
    }

    private sealed class Load : IDataKeys, ICallerIdentity, ICallMemo
    {
        public ClaimsPrincipal User { get; } = new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ada")], "cookie"));

        public Task<TResult> CallAsync<TResult>(string function, object arguments, Func<Task<TResult>> call) => call();

        public void Read(string key)
        {
        }

        public void Invalidate(string key)
        {
        }
    }
}

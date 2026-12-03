using Microsoft.AspNetCore.Builder;

namespace ModelThreads;

internal static class Hosts
{
    public static async Task<int> RunAsync()
    {
        await using var first = await StartAsync();
        await using var second = await StartAsync();
        var answers = new List<string> { await HomeAsync(first, "first"), await HomeAsync(second, "second") };
        await first.StopAsync();
        await using var third = await StartAsync();
        answers.Add(await HomeAsync(third, "third"));
        foreach (var answer in answers)
        {
            Console.WriteLine(answer);
        }

        return 0;
    }

    private static async Task<WebApplication> StartAsync()
    {
        var builder = AiorosApplication.CreateBuilder(["--urls=http://127.0.0.1:0"]);
        builder.Services.AddSingleton<Models.IIcons, Models.Icons>();
        var app = builder.Build();
        app.MapAioros();
        await app.StartAsync();
        return app;
    }

    private static async Task<string> HomeAsync(WebApplication app, string name)
    {
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        using var answer = await client.GetAsync(new Uri("/", UriKind.Relative));
        return $"{name}: {(int)answer.StatusCode}";
    }
}

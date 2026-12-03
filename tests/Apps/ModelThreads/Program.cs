using ModelThreads.Models;

if (Environment.GetEnvironmentVariable("MODEL_THREADS_HOSTS") is "3")
{
    return await ModelThreads.Hosts.RunAsync();
}

var builder = AiorosApplication.CreateBuilder(args);
builder.Services.AddSingleton<IIcons, Icons>();
var app = builder.Build();
app.MapAioros();
return app.RunAioros();

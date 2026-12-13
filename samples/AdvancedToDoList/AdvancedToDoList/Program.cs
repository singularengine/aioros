using AdvancedToDoList;
using AdvancedToDoList.Properties;
using AdvancedToDoList.Services;
using CommunityToolkit.Mvvm.Messaging;

var builder = AiorosApplication.CreateBuilder(args);
builder.AddNavigation<IAppNavigator>();
builder.Services.AddScoped<IMessenger>(_ => new WeakReferenceMessenger());
builder.Services.AddSingleton<ISettingsStorageService, DefaultSettingsStorageService>();
builder.Services.AddSingleton<Aioros.Pages.IPrecompileSource, PrecompileUrls>();

var app = builder.Build();
if (builder.Role != Aioros.Hosting.AiorosRole.Server)
{
    App.Services = app.Services;
    await Settings.Default.LoadSettingsAsync();
}

app.MapAioros();
return app.RunAioros();

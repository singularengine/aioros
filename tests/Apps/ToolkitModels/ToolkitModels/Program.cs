using ToolkitModels.Modules;

var builder = AiorosApplication.CreateBuilder(args);
builder.Services.AddSingleton<ICart, MemoryCart>();
var app = builder.Build();
app.MapAioros();
return app.RunAioros();

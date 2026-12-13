var builder = AiorosApplication.CreateBuilder(args);
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();
app.MapAioros();
return app.RunAioros();

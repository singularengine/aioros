using Dispatch;
using Dispatch.Data;

var builder = AiorosApplication.CreateBuilder(args);
builder.Services.AddSingleton<IInventorySource, InMemoryInventory>();
builder.Services.AddSingleton<IOrderSource, InMemoryOrders>();
builder.Services.AddSingleton<ITechnicianSource, InMemoryTechnicians>();
builder.Services.AddSingleton<IReportSource, InMemoryReports>();
builder.Services.AddSingleton<IOverviewSource, InMemoryOverview>();
builder.Services.AddSingleton<Aioros.Pages.IPrecompileSource, PrecompileUrls>();
var app = builder.Build();
app.MapAioros();
return app.RunAioros();

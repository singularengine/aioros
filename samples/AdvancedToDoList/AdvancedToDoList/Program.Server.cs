using AdvancedToDoList.Desktop.Services;
using AdvancedToDoList.Helper;
using AdvancedToDoList.Services;
using Aioros.Hosting;

static partial class AiorosApplication
{
    static partial void Server(WebApplicationBuilder builder)
    {
        builder.AddServerFunction<IToDoItemService, ToDoItemService>("todo");
        builder.AddServerFunction<ICategoryService, CategoryService>("categories");
        builder.AddServerFunction<IToDoListDataService, ToDoListDataService>("data");
        builder.Services.AddScoped<DatabaseHelper>();
        if (builder.Role == AiorosRole.InProcess)
        {
            builder.Services.AddSingleton<IDatabaseService, DesktopDbService>();
        }
        else
        {
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSingleton<DemoDatabases>();
            builder.Services.AddSingleton<IDatabaseService, DemoDatabaseService>();
        }
    }

    static partial void Server(WebApplication app)
    {
        if (app.Services.GetRequiredService<AiorosMode>().Role == AiorosRole.Server)
        {
            app.Use(DemoDatabaseService.IdentifyVisitorAsync);
            app.MapGet("/export.json", async (IToDoListDataService data) =>
                Results.File(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(await data.ExportAsync(), JsonContextHelper.Default.DatabaseDto), "application/json", "ToDoList.json"));
        }
    }
}

using Npgsql;
using ViewScale.Data;

static partial class AiorosApplication
{
    static partial void Server(WebApplicationBuilder builder)
    {
        if (Environment.GetEnvironmentVariable("VIEWSCALE_DATA") == "postgres")
        {
            var connection = Environment.GetEnvironmentVariable("VIEWSCALE_PG")
                ?? throw new InvalidOperationException("VIEWSCALE_PG is required with VIEWSCALE_DATA=postgres.");
            builder.Services.AddSingleton(NpgsqlDataSource.Create(connection));
            builder.Services.AddSingleton<IRowSource, PostgresRows>();
        }
        else
        {
            builder.Services.AddSingleton<IRowSource, MemoryRows>();
        }
    }
}

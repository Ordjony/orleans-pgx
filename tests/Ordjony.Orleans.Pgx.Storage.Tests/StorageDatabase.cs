using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Orleans.Hosting;
using Orleans.Runtime;
using Orleans.Storage;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Storage.Tests;

internal sealed class StorageDatabase : IAsyncDisposable
{
    public const string SnakeCaseStorage = "SnakeCase";

    private readonly PostgresDatabase database;
    private readonly IHost host;

    private StorageDatabase(PostgresDatabase database)
    {
        this.database = database;
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.UseOrleans(silo => silo
            .UsePgxOrleans(options => options.ConnectionString = database.ConnectionString)
            .AddGrainStorageAsDefault()
            .AddGrainStorage(SnakeCaseStorage, options => options.SerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
            }));
        host = builder.Build();
    }

    public IGrainStorage Default => host.Services.GetRequiredKeyedService<IGrainStorage>("Default");

    public IGrainStorage SnakeCase => host.Services.GetRequiredKeyedService<IGrainStorage>(SnakeCaseStorage);

    public static async Task<StorageDatabase> CreateAsync(PostgresFixture fixture)
    {
        var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);

        var services = new ServiceCollection();
        services.AddPgxOrleans(options => options.ConnectionString = database.ConnectionString).AddGrainStorage();
        await using (var provider = services.BuildServiceProvider())
        {
            await provider.MigratePgxOrleansAsync(TestContext.Current.CancellationToken);
        }

        return new StorageDatabase(database);
    }

    public static GrainId CreateGrainId(string key = "1") => GrainId.Create("counter", key);

    public async Task<T?> QueryScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        var value = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
        return value is DBNull or null ? default : (T)value;
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        host.Dispose();
        await database.DisposeAsync();
    }
}

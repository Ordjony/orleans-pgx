using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using Orleans;
using Orleans.Runtime;
using Orleans.Serialization.Serializers;
using Orleans.Storage;

namespace Ordjony.Orleans.Pgx.Storage;

internal sealed partial class PgxGrainStorage : IGrainStorage
{
    private readonly string name;
    private readonly NpgsqlDataSource dataSource;
    private readonly JsonSerializerOptions serializerOptions;
    private readonly IActivatorProvider activatorProvider;
    private readonly ILogger<PgxGrainStorage> logger;

    public PgxGrainStorage(
        string name,
        NpgsqlDataSource dataSource,
        PgxGrainStorageOptions options,
        IActivatorProvider activatorProvider,
        ILogger<PgxGrainStorage> logger)
    {
        this.name = name;
        this.dataSource = dataSource;
        this.activatorProvider = activatorProvider;
        this.logger = logger;
        serializerOptions = options.SerializerOptions;
        if (!serializerOptions.IsReadOnly)
        {
            // jsonb stores object keys sorted by length, so a "$type" discriminator rarely stays the first property.
            serializerOptions.AllowOutOfOrderMetadataProperties = true;
        }

        serializerOptions.MakeReadOnly(populateMissingResolver: true);
    }

    public Task ReadStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) =>
        ReadStateAsync(stateName, grainId, grainState, CancellationToken.None);

    public async Task ReadStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stateName);
        ArgumentNullException.ThrowIfNull(grainState);

        await using var command = CreateKeyedCommand(StorageSql.Read, stateName, grainId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            ResetState(grainState);
            return;
        }

        var payload = reader.GetFieldValue<byte[]>(0);
        var etag = reader.GetString(1);

        try
        {
            grainState.State = JsonSerializer.Deserialize(payload, GetTypeInfo<T>());
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            LogDeserializationFailed(exception, name, stateName, grainId, typeof(T));
            throw;
        }

        grainState.ETag = etag;
        grainState.RecordExists = true;
    }

    public Task WriteStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) =>
        WriteStateAsync(stateName, grainId, grainState, CancellationToken.None);

    public async Task WriteStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stateName);
        ArgumentNullException.ThrowIfNull(grainState);

        var payload = JsonSerializer.SerializeToUtf8Bytes(grainState.State, GetTypeInfo<T>());
        var newETag = Guid.NewGuid().ToString("N");

        await using var command = CreateKeyedCommand(grainState.ETag is null ? StorageSql.Insert : StorageSql.Update, stateName, grainId);
        command.Parameters.Add(new NpgsqlParameter<byte[]>("payload", NpgsqlDbType.Jsonb) { TypedValue = payload });
        command.Parameters.Add(new NpgsqlParameter<string>("etag", newETag));
        if (grainState.ETag is null)
        {
            command.Parameters.Add(new NpgsqlParameter<string>("grain_type", grainId.Type.ToString()!));
        }
        else
        {
            command.Parameters.Add(new NpgsqlParameter<string>("expected_etag", grainState.ETag));
        }

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw await CreateConflictAsync("Write", stateName, grainId, grainState.ETag, cancellationToken);
        }

        grainState.ETag = newETag;
        grainState.RecordExists = true;
    }

    public Task ClearStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) =>
        ClearStateAsync(stateName, grainId, grainState, CancellationToken.None);

    public async Task ClearStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stateName);
        ArgumentNullException.ThrowIfNull(grainState);

        if (grainState.ETag is null)
        {
            var storedETag = await ReadStoredETagAsync(stateName, grainId, cancellationToken);
            if (storedETag is not null)
            {
                throw CreateConflict("Clear", stateName, grainId, storedETag, null);
            }
        }
        else
        {
            await using var command = CreateKeyedCommand(StorageSql.Delete, stateName, grainId);
            command.Parameters.Add(new NpgsqlParameter<string>("expected_etag", grainState.ETag));
            if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
            {
                var storedETag = await ReadStoredETagAsync(stateName, grainId, cancellationToken);
                if (storedETag is not null)
                {
                    throw CreateConflict("Clear", stateName, grainId, storedETag, grainState.ETag);
                }
            }
        }

        ResetState(grainState);
    }

    private NpgsqlCommand CreateKeyedCommand(string sql, string stateName, GrainId grainId)
    {
        var command = dataSource.CreateCommand(sql);
        command.Parameters.Add(new NpgsqlParameter<string>("grain_id", grainId.ToString()));
        command.Parameters.Add(new NpgsqlParameter<string>("state_name", stateName));
        return command;
    }

    private async Task<string?> ReadStoredETagAsync(string stateName, GrainId grainId, CancellationToken cancellationToken)
    {
        await using var command = CreateKeyedCommand(StorageSql.ReadETag, stateName, grainId);
        return (string?)await command.ExecuteScalarAsync(cancellationToken);
    }

    private async Task<InconsistentStateException> CreateConflictAsync(
        string operation,
        string stateName,
        GrainId grainId,
        string? currentETag,
        CancellationToken cancellationToken)
    {
        var storedETag = await ReadStoredETagAsync(stateName, grainId, cancellationToken);
        return CreateConflict(operation, stateName, grainId, storedETag, currentETag);
    }

    private InconsistentStateException CreateConflict(string operation, string stateName, GrainId grainId, string? storedETag, string? currentETag) =>
        new(
            $"{operation} of state '{stateName}' for grain {grainId} in storage '{name}' failed: the stored etag '{storedETag ?? "<none>"}' "
            + $"does not match the expected etag '{currentETag ?? "<none>"}'.",
            storedETag,
            currentETag);

    private void ResetState<T>(IGrainState<T> grainState)
    {
        grainState.State = activatorProvider.GetActivator<T>().Create();
        grainState.ETag = null;
        grainState.RecordExists = false;
    }

    private JsonTypeInfo<T?> GetTypeInfo<T>() => serializerOptions.GetTypeInfo<T?>();

    [LoggerMessage(Level = LogLevel.Error, Message = "Storage '{Storage}' could not deserialize state '{StateName}' of grain {GrainId} as {StateType}")]
    private partial void LogDeserializationFailed(Exception exception, string storage, string stateName, GrainId grainId, Type stateType);
}

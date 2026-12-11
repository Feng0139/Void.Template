using System.Text.Json;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Void.Core.Caching;
using Void.Core.Options;

namespace Void.Composition.Caching;

public sealed class RedisCacheManager : ICacheManager
{
    private const string TakeScript = """
        local value = redis.call('GET', KEYS[1])
        if value then
            redis.call('DEL', KEYS[1])
        end
        return value
        """;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IConnectionMultiplexer _connectionMultiplexer;
    private readonly IDatabase _database;
    private readonly int _databaseIndex;
    private readonly string _keyPrefix;
    private readonly int _deleteBatchSize;

    public RedisCacheManager(
        IConnectionMultiplexer connectionMultiplexer,
        IOptions<CacheOptions> options)
    {
        var cacheSettings = options.Value;
        _connectionMultiplexer = connectionMultiplexer;
        _databaseIndex = cacheSettings.RedisDatabaseIndex;
        _keyPrefix = cacheSettings.GetNormalizedKeyPrefix();
        _deleteBatchSize = cacheSettings.DeleteBatchSize > 0 ? cacheSettings.DeleteBatchSize : CacheOptions.DefaultDeleteBatchSize;

        _database = connectionMultiplexer.GetDatabase(_databaseIndex);
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        where T : class
    {
        var value = await _database.StringGetAsync(FormatKey(key)).WaitAsync(cancellationToken).ConfigureAwait(false);

        return value.IsNullOrEmpty
            ? null
            : JsonSerializer.Deserialize<T>(value.ToString(), JsonOptions);
    }

    public async Task<T?> TakeAsync<T>(string key, CancellationToken cancellationToken = default)
        where T : class
    {
        var result = await _database
            .ScriptEvaluateAsync(TakeScript, [new RedisKey(FormatKey(key))])
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        var value = (string?)result;

        return string.IsNullOrEmpty(value)
            ? null
            : JsonSerializer.Deserialize<T>(value, JsonOptions);
    }

    public Task SetAsync(
        string key,
        object value,
        TimeSpan? expiry = null,
        CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(value, JsonOptions);

        return _database
            .StringSetAsync(FormatKey(key), json, expiry)
            .WaitAsync(cancellationToken);
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        return _database.KeyDeleteAsync(FormatKey(key)).WaitAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        return _database.KeyExistsAsync(FormatKey(key)).WaitAsync(cancellationToken);
    }

    public async Task<T?> GetOrSetAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan? expiry = null,
        CancellationToken cancellationToken = default) where T : class
    {
        var cached = await GetAsync<T>(key, cancellationToken).ConfigureAwait(false);

        if (cached is not null)
            return cached;

        var value = await factory(cancellationToken).ConfigureAwait(false);

        if (value is not null)
            await SetAsync(key, value, expiry, cancellationToken).ConfigureAwait(false);

        return value;
    }

    public async Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var endpoints = _connectionMultiplexer.GetEndPoints();

        foreach (var endpoint in endpoints)
        {
            var server = _connectionMultiplexer.GetServer(endpoint);

            if (!server.IsConnected || server.IsReplica)
                continue;

            var batch = new List<RedisKey>(_deleteBatchSize);

            // server.Keys uses SCAN internally (never the blocking KEYS command).
            // Delete in bounded batches as we stream, so a huge prefix never blocks
            // Redis with a single massive DEL nor accumulates all keys in memory.
            var pattern = $"{FormatKey(prefix)}*";
            await foreach (var key in server.KeysAsync(_databaseIndex, pattern: pattern, pageSize: _deleteBatchSize)
                               .WithCancellation(cancellationToken)
                               .ConfigureAwait(false))
            {
                batch.Add(key);

                if (batch.Count >= _deleteBatchSize)
                {
                    await DeleteBatchAsync(batch, cancellationToken).ConfigureAwait(false);
                    batch.Clear();
                }
            }

            if (batch.Count > 0)
                await DeleteBatchAsync(batch, cancellationToken).ConfigureAwait(false);
        }
    }

    private string FormatKey(string key) => CacheOptions.FormatKey(_keyPrefix, key);

    private async Task DeleteBatchAsync(List<RedisKey> batch, CancellationToken cancellationToken)
    {
        try
        {
            await _database.KeyDeleteAsync([.. batch]).WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (RedisServerException ex) when (ex.Message.Contains("CROSSSLOT", StringComparison.OrdinalIgnoreCase))
        {
            // Redis Cluster rejects multi-key DEL across hash slots; fall back to per-key deletes.
            foreach (var key in batch)
                await _database.KeyDeleteAsync(key).WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}